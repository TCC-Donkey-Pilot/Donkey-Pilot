/*
 * sensor_servo_serial.ino
 *
 * Chaminé normal (por enquanto a única com hardware montado): detecta esferas pelo par
 * emissor/receptor IR e avisa o Unity pela serial; libera o servo só quando o Unity
 * mandar — nunca sozinho. Diferente do sketch de bring-up da Etapa 5
 * (sensor_servo_combinado), que só testava se o sensor e o servo funcionavam isolados,
 * sem falar com o jogo.
 *
 * Detecção e liberação são INDEPENDENTES uma da outra:
 * - A detecção roda sempre, sem parar pra esperar nada — várias esferas seguidas geram
 *   várias mensagens BALL_DETECTED seguidas, sem precisar de um RELEASE_BALL entre elas.
 * - Cada RELEASE_BALL recebido entra numa fila (`liberacoesPendentes`); um laço separado
 *   abre/fecha o servo processando essa fila uma liberação de cada vez, sem perder
 *   nenhuma mesmo se chegarem várias em sequência rápida.
 *
 * Protocolo (uma mensagem por linha, terminada em '\n'):
 *   Arduino -> Unity: "READY"          (ao ligar/resetar, antes de aceitar comandos)
 *                     "BALL_DETECTED"  (esfera passou pelo sensor)
 *   Unity   -> Arduino: "RELEASE_BALL" (enfileira uma liberação do servo)
 *
 * Sem hardware de retenção ainda (Etapa 6 do guia de bring-up não construída): a esfera
 * passa direto pelo sensor, não fica fisicamente presa esperando o servo abrir. Este
 * sketch serve pra validar a integração Arduino <-> Unity (mensagens chegando nos dois
 * sentidos), não o mecanismo físico final de retenção/fila de esferas.
 *
 * Calibração automática: os limiares do sensor não são fixos, são calculados sozinhos a
 * cada boot/reset (calibrarSensor(), chamada em setup()), a partir de uma leitura "livre"
 * medida na hora. Isso adapta o sensor à luz ambiente e à distância atual sem precisar
 * editar o código toda vez -- MAS exige que o caminho do sensor esteja livre no instante
 * em que o Arduino liga/reseta (o que acontece toda vez que o Unity conecta).
 */

#include <Servo.h>

const int pinoEmissor = 8;
const int pinoReceptor = A0;
const int pinoServo = 9;

// Em vez de limiares fixos, o Arduino mede sozinho a leitura "livre" assim que liga
// (calibrarSensor(), chamada em setup()) e calcula os dois limiares a partir dela. Isso
// faz o sensor se adaptar à luz ambiente e à distância atual do sensor automaticamente a
// cada boot/reset, em vez de depender de um número fixo calibrado numa sessão específica
// -- já vimos a leitura "livre" variar bastante entre sessões (270, depois 680, depois
// 700) só por causa de luz/realinhamento, e isso quebrava os limiares fixos.
//
// IMPORTANTE: como a calibração assume que o caminho está livre no instante do boot,
// não pode ter nada bloqueando o sensor quando o Arduino liga/reseta (o que acontece
// toda vez que o Unity conecta, por causa do DtrEnable). Se tiver uma esfera parada ali
// bem na hora do boot, a calibração sai errada.
const int margemBloqueado = 150;  // esfera deve elevar a leitura pelo menos isso acima do "livre" medido no boot
const int margemLivre = 60;       // volta a considerar "livre" quando cair a esse tanto acima do "livre" medido no boot

int limiarBloqueado;
int limiarLivre;

const int anguloTravado = 0;       // AJUSTAR na Etapa 6, quando o mecanismo existir
const int anguloLiberado = 90;     // AJUSTAR na Etapa 6, quando o mecanismo existir

const unsigned long tempoLiberado = 500;  // ms que o servo fica na posição "liberado"
const unsigned long cooldownDeteccao = 1000; // ms mínimos entre duas detecções de esfera

// O servo, ao se mexer, derruba brevemente a tensão de 5V (mesmo sintoma que já estava
// anotado no guia de bring-up: "leitura do sensor pula quando o servo se move"). Isso
// engana o sensor e conta como uma falsa esfera. Paliativo aqui: ignorar o sensor durante
// o movimento do servo e por mais um tempinho depois. O jeito definitivo continua sendo
// uma fonte externa de 5V pro servo (Etapa 6) -- isso aqui só reduz o problema, sob carga
// (segurando o peso de uma esfera de verdade) ele pode voltar a acontecer.
const unsigned long pausaSensorAposServoMs = 400;
unsigned long marcaUltimoMovimentoServo = 0;

enum EstadoServo {
  FECHADO,
  ABERTO
};

Servo meuServo;

bool feixeBloqueado = false;      // estado atual do feixe, já com a histerese aplicada
unsigned long marcaDeteccao = 0;  // último instante em que uma esfera foi detectada

EstadoServo estadoServo = FECHADO;
unsigned long marcaAberturaServo = 0;
int liberacoesPendentes = 0;      // quantos RELEASE_BALL ainda faltam processar

String bufferEntrada = "";

void setup() {
  pinMode(pinoEmissor, OUTPUT);
  digitalWrite(pinoEmissor, HIGH);
  meuServo.attach(pinoServo);
  meuServo.write(anguloTravado);

  Serial.begin(9600);

  calibrarSensor();

  Serial.println("READY");
}

// Mede a leitura "livre" (várias amostras, com o caminho do sensor desobstruído) e
// calcula os dois limiares em cima dela. Ver comentário de margemBloqueado/margemLivre.
void calibrarSensor() {
  const int amostras = 20;
  long soma = 0;

  for (int i = 0; i < amostras; i++) {
    soma += analogRead(pinoReceptor);
    delay(5);
  }

  int baseLivre = soma / amostras;
  limiarBloqueado = baseLivre + margemBloqueado;
  limiarLivre = baseLivre + margemLivre;
}

void loop() {
  lerComandosSerial();
  verificarSensor();   // sempre ativo, não depende do estado do servo
  atualizarServo();    // processa a fila de liberações pendentes, uma de cada vez
}

void verificarSensor() {
  // Ignora o sensor enquanto o servo está aberto e por pausaSensorAposServoMs depois de
  // qualquer movimento dele (abrir OU fechar) -- é quando a tensão costuma cair.
  if (estadoServo == ABERTO || (millis() - marcaUltimoMovimentoServo) < pausaSensorAposServoMs) {
    return;
  }

  int leitura = analogRead(pinoReceptor);

  // Debug -- religar as duas linhas abaixo pra acompanhar a leitura ao vivo (ex: pra
  // conferir se a calibração automática do boot ficou razoável, ou ajustar
  // margemBloqueado/margemLivre). O prefixo "LEITURA:" faz o Unity mostrar isso de forma
  // legível em vez de "mensagem desconhecida" (ver SerialBallCommunication.HandleMessage).
  // Serial.print("LEITURA:");
  // Serial.println(leitura);

  bool podeDetectar = (millis() - marcaDeteccao) > cooldownDeteccao;

  // Histerese: só considera "ficou bloqueado" acima de limiarBloqueado, e só volta a
  // considerar "livre" abaixo de limiarLivre. Entre os dois, mantém o estado anterior,
  // então ruído da leitura perto da borda não conta como uma nova transição.
  if (!feixeBloqueado && leitura > limiarBloqueado) {
    feixeBloqueado = true;

    // Só dispara no instante em que passou de livre -> bloqueado, pra não detectar a
    // mesma esfera várias vezes se ela demorar pra atravessar o feixe.
    if (podeDetectar) {
      Serial.println("BALL_DETECTED");
      marcaDeteccao = millis();
    }
  } else if (feixeBloqueado && leitura < limiarLivre) {
    feixeBloqueado = false;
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
      bufferEntrada += c;
    }
  }
}

void processarComando(const String &comando) {
  if (comando == "RELEASE_BALL") {
    liberacoesPendentes++;
  }
}
