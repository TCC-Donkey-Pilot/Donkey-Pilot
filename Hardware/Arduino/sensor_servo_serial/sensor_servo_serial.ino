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
 */

#include <Servo.h>

const int pinoEmissor = 8;
const int pinoReceptor = A0;
const int pinoServo = 9;

// Dois limiares (histerese) em vez de um só: acima de limiarBloqueado conta como esfera
// bloqueando o feixe, abaixo de limiarLivre conta como feixe livre de novo. Entre os
// dois fica uma "faixa morta" que evita ficar alternando por causa de ruído da leitura
// perto da borda. Recalibrar aqui sempre que a distância emissor/receptor mudar --
// meça o "livre" e o "com esfera" com a linha de debug (Serial.println(leitura), logo
// abaixo) e escolha um valor no meio de cada faixa, com folga.
const int limiarBloqueado = 850;
const int limiarLivre = 750;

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
  Serial.println("READY");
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
  // Serial.println(leitura);  // debug de calibração -- religar só se precisar recalibrar
                                // limiarBloqueado/limiarLivre (ex: mudou a distância do
                                // sensor). Desligado agora porque manda uma linha por
                                // volta do loop() sem parar, o que o Unity não separa de
                                // BALL_DETECTED/READY e loga como "mensagem desconhecida"
                                // a cada uma -- enche o Console e disfarça o que importa.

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
