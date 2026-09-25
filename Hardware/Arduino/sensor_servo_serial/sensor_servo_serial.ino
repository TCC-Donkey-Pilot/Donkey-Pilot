/*
 * sensor_servo_serial.ino
 *
 * As duas chaminés (normal e fornalha/foguinho): cada uma com seu próprio par
 * emissor/receptor IR, avisando o Unity pela serial quando uma esfera passa. Libera o
 * servo só quando o Unity mandar -- nunca sozinho.
 *
 * Detecção e liberação são INDEPENDENTES uma da outra:
 * - A detecção roda sempre nos dois sensores, sem parar pra esperar nada -- várias
 *   esferas seguidas (na mesma chaminé ou em chaminés diferentes) geram várias mensagens
 *   BALL_DETECTED/BALL_DETECTED_FIREBALL seguidas, sem precisar de um RELEASE_BALL entre
 *   elas.
 * - Cada RELEASE_BALL recebido entra numa fila (`liberacoesPendentes`); um laço separado
 *   abre/fecha o servo processando essa fila uma liberação de cada vez, sem perder
 *   nenhuma mesmo se chegarem várias em sequência rápida.
 * - Só existe UM servo, compartilhado pelas duas chaminés: RELEASE_BALL não diz de qual
 *   chaminé é, e não precisa dizer -- é assim mesmo que o jogo funciona (ver
 *   IBallCommunication.cs / BallReleaseBridge.cs no lado do Unity).
 *
 * Protocolo (uma mensagem por linha, terminada em '\n'):
 *   Arduino -> Unity: "READY"                   (ao ligar/resetar, antes de aceitar comandos)
 *                     "BALL_DETECTED"           (esfera passou pelo sensor da chaminé normal)
 *                     "BALL_DETECTED_FIREBALL"  (esfera passou pelo sensor da chaminé da fornalha)
 *                     "WARN:A1_SUSPEITO"        (ver calibração automática, mais abaixo)
 *   Unity   -> Arduino: "RELEASE_BALL"          (enfileira uma liberação do servo)
 *
 * Sem hardware de retenção ainda (Etapa 6 do guia de bring-up não construída): a esfera
 * passa direto pelo sensor, não fica fisicamente presa esperando o servo abrir. Este
 * sketch serve pra validar a integração Arduino <-> Unity (mensagens chegando nos dois
 * sentidos), não o mecanismo físico final de retenção/fila de esferas.
 *
 * Calibração automática: os limiares de cada sensor não são fixos, são calculados
 * sozinhos a cada boot/reset (calibrarSensor(), chamada em setup() pra cada sensor), a
 * partir de uma leitura "livre" medida na hora. Isso adapta os sensores à luz ambiente e
 * à distância atual sem precisar editar o código toda vez -- já vimos a leitura "livre"
 * variar bastante entre sessões (270, depois 680, depois 700) só por causa de
 * luz/realinhamento, e isso quebrava limiares fixos.
 *
 * IMPORTANTE: como a calibração assume que o caminho está livre no instante do boot, os
 * DOIS canos precisam estar vazios quando o Arduino liga/reseta (o que acontece toda vez
 * que o Unity conecta, por causa do DtrEnable). Se tiver uma esfera parada em algum dos
 * dois bem na hora do boot, a calibração daquele sensor sai errada.
 *
 * Proteção contra fio solto: se o fio do receptor de um sensor se soltar, o pino
 * analógico correspondente fica "flutuando" e tende a copiar a leitura do outro pino
 * analógico próximo -- nesse caso os dois sensores calibrariam quase no mesmo valor. Se
 * isso acontecer no boot, o Arduino avisa "WARN:A1_SUSPEITO" pela serial (não trava nem
 * impede o jogo de funcionar, só ajuda a perceber o problema).
 */

#include <Servo.h>

// Cada sensor (chaminé) tem seu próprio par emissor/receptor, seus próprios limiares
// (calibrados sozinhos, ver calibrarSensor()) e seu próprio estado de detecção -- os
// sensores não sabem nada um do outro, só dividem o mesmo servo (ver atualizarServo()).
struct Sensor {
  int pinoEmissor;
  int pinoReceptor;
  const char *mensagemDeteccao;
  int limiarBloqueado;
  int limiarLivre;
  bool feixeBloqueado;
  unsigned long marcaDeteccao;
};

Sensor sensores[2] = {
  { 8, A0, "BALL_DETECTED",          0, 0, false, 0 },  // chaminé normal
  { 7, A1, "BALL_DETECTED_FIREBALL", 0, 0, false, 0 },  // chaminé da fornalha (foguinho)
};

const int pinoServo = 9;

// Ver "Calibração automática" no cabeçalho. Os limiares ficam dentro de cada Sensor,
// calculados em calibrarSensor(); estas duas margens valem para os dois sensores.
const int margemBloqueado = 150;  // esfera deve elevar a leitura pelo menos isso acima do "livre" medido no boot
const int margemLivre = 60;       // volta a considerar "livre" quando cair a esse tanto acima do "livre" medido no boot

// Se as duas bases calibradas ficarem mais perto que isso uma da outra, é sinal de que
// um dos receptores pode estar com o fio solto (ver "Proteção contra fio solto" no
// cabeçalho) -- os valores normais dos dois sensores costumam ficar bem mais afastados
// que isso quando estão ligados de verdade a pares emissor/receptor diferentes.
const int margemBaseSuspeita = 15;

const int anguloTravado = 0;       // AJUSTAR na Etapa 6, quando o mecanismo existir
const int anguloLiberado = 90;     // AJUSTAR na Etapa 6, quando o mecanismo existir

const unsigned long tempoLiberado = 500;  // ms que o servo fica na posição "liberado"
const unsigned long cooldownDeteccao = 1000; // ms mínimos entre duas detecções do mesmo sensor

// O servo, ao se mexer, derruba brevemente a tensão de 5V (mesmo sintoma que já estava
// anotado no guia de bring-up: "leitura do sensor pula quando o servo se move"). Isso
// engana os sensores e conta como uma falsa esfera -- os dois sensores dividem os mesmos
// 5V, então essa pausa vale pros dois. Paliativo aqui: ignorar os sensores durante o
// movimento do servo e por mais um tempinho depois. O jeito definitivo continua sendo
// uma fonte externa de 5V pro servo (Etapa 6) -- isso aqui só reduz o problema, sob carga
// (segurando o peso de uma esfera de verdade) ele pode voltar a acontecer.
const unsigned long pausaSensorAposServoMs = 400;
unsigned long marcaUltimoMovimentoServo = 0;

enum EstadoServo {
  FECHADO,
  ABERTO
};

Servo meuServo;

EstadoServo estadoServo = FECHADO;
unsigned long marcaAberturaServo = 0;
int liberacoesPendentes = 0;      // quantos RELEASE_BALL ainda faltam processar

// Tamanho máximo de uma linha de comando vinda do Unity. Nenhum comando real (hoje só
// "RELEASE_BALL") chega perto disso -- é só uma trava pra não deixar a String crescer
// sem limite se chegar algum ruído na serial sem um '\n' correspondente.
const int tamanhoMaximoBuffer = 32;
String bufferEntrada = "";

void setup() {
  for (int i = 0; i < 2; i++) {
    pinMode(sensores[i].pinoEmissor, OUTPUT);
    digitalWrite(sensores[i].pinoEmissor, HIGH);
  }

  meuServo.attach(pinoServo);
  meuServo.write(anguloTravado);

  // O servo se mexendo aqui derruba o 5V por um instante (mesmo motivo do
  // pausaSensorAposServoMs) -- espera estabilizar antes de calibrar os sensores, senão a
  // base "livre" medida sai contaminada por esse solavanco.
  delay(500);

  Serial.begin(9600);

  int base0 = calibrarSensor(sensores[0]);
  int base1 = calibrarSensor(sensores[1]);

  Serial.println("READY");

  if (abs(base0 - base1) < margemBaseSuspeita) {
    Serial.println("WARN:A1_SUSPEITO");
  }
}

// Mede a leitura "livre" do sensor (várias amostras, com o caminho desobstruído) e
// calcula os dois limiares dele em cima disso. Retorna a base medida (usada só pra
// comparar os dois sensores e detectar fio solto, ver margemBaseSuspeita).
int calibrarSensor(Sensor &sensor) {
  const int amostras = 20;
  long soma = 0;

  for (int i = 0; i < amostras; i++) {
    soma += analogRead(sensor.pinoReceptor);
    delay(5);
  }

  int baseLivre = soma / amostras;
  sensor.limiarBloqueado = baseLivre + margemBloqueado;
  sensor.limiarLivre = baseLivre + margemLivre;
  return baseLivre;
}

void loop() {
  lerComandosSerial();

  // Debug -- religar pra acompanhar as duas leituras ao vivo (ex: pra conferir se a
  // calibração automática do boot ficou razoável, ou ajustar margemBloqueado/
  // margemLivre). O prefixo "LEITURA:" faz o Unity mostrar isso de forma legível em vez
  // de "mensagem desconhecida" (ver SerialBallCommunication.HandleMessage).
  Serial.print("LEITURA:S1=");
  Serial.print(analogRead(sensores[0].pinoReceptor));
  Serial.print(",S2=");
  Serial.println(analogRead(sensores[1].pinoReceptor));

  verificarSensor(sensores[0]);
  verificarSensor(sensores[1]);
  atualizarServo();    // processa a fila de liberações pendentes, uma de cada vez
}

void verificarSensor(Sensor &sensor) {
  // Ignora os sensores enquanto o servo está aberto e por pausaSensorAposServoMs depois
  // de qualquer movimento dele (abrir OU fechar) -- é quando a tensão costuma cair.
  if (estadoServo == ABERTO || (millis() - marcaUltimoMovimentoServo) < pausaSensorAposServoMs) {
    return;
  }

  int leitura = analogRead(sensor.pinoReceptor);
  bool podeDetectar = (millis() - sensor.marcaDeteccao) > cooldownDeteccao;

  // Histerese: só considera "ficou bloqueado" acima de limiarBloqueado, e só volta a
  // considerar "livre" abaixo de limiarLivre. Entre os dois, mantém o estado anterior,
  // então ruído da leitura perto da borda não conta como uma nova transição.
  if (!sensor.feixeBloqueado && leitura > sensor.limiarBloqueado) {
    sensor.feixeBloqueado = true;

    // Só dispara no instante em que passou de livre -> bloqueado, pra não detectar a
    // mesma esfera várias vezes se ela demorar pra atravessar o feixe.
    if (podeDetectar) {
      Serial.println(sensor.mensagemDeteccao);
      sensor.marcaDeteccao = millis();
    }
  } else if (sensor.feixeBloqueado && leitura < sensor.limiarLivre) {
    sensor.feixeBloqueado = false;
  }
}

void atualizarServo() {
  if (estadoServo == FECHADO && liberacoesPendentes > 0) {
    meuServo.write(anguloLiberado);
    estadoServo = ABERTO;
    marcaAberturaServo = millis();
    marcaUltimoMovimentoServo = millis();
    liberacoesPendentes--;
  } else if (estadoServo == ABERTO && millis() - marcaAberturaServo >= tempoLiberado) {
    meuServo.write(anguloTravado);
    estadoServo = FECHADO;
    marcaUltimoMovimentoServo = millis();
  }
}

void lerComandosSerial() {
  while (Serial.available() > 0) {
    char c = Serial.read();

    if (c == '\n') {
      bufferEntrada.trim();
      processarComando(bufferEntrada);
      bufferEntrada = "";
    } else if (c != '\r') {
      if (bufferEntrada.length() < tamanhoMaximoBuffer) {
        bufferEntrada += c;
      } else {
        // Linha maior que o esperado (ruído na serial, sem '\n' correspondente) --
        // descarta em vez de deixar a String crescer sem limite.
        bufferEntrada = "";
      }
    }
  }
}

void processarComando(const String &comando) {
  if (comando == "RELEASE_BALL") {
    liberacoesPendentes++;
  }
  // Qualquer outro comando é ignorado.
}
