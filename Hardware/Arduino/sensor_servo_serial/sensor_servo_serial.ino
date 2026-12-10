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
 *   Arduino -> Unity: "READY"                     (ao ligar/resetar, antes de aceitar comandos)
 *                     "BALL_DETECTED"             (esfera passou pelo sensor da chaminé normal)
 *                     "BALL_DETECTED_FIREBALL"    (esfera passou pelo sensor da chaminé da fornalha)
 *                     "WARN:A1_SUSPEITO"          (ver "Proteção contra fio solto", mais abaixo)
 *                     "WARN:S1_RUIDOSO" / "S2_..." (calibração daquele sensor instável, ver "Diagnóstico automático")
 *                     "WARN:S1_LIMIAR_INATINGIVEL" / "S2_..." (idem)
 *   Unity   -> Arduino: "RELEASE_BALL"            (enfileira uma liberação do servo)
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
 *
 * Diagnóstico automático da calibração: além do fio solto acima, calibrarSensor() marca
 * dois outros problemas por sensor, avisados pela serial logo depois do "READY":
 * - "WARN:S1_RUIDOSO" (ou "S2_RUIDOSO"): as 20 amostras usadas pra calibrar variaram mais
 *   que margemRuidoMaximo entre si -- a leitura "livre" não ficou parada num valor só,
 *   sintoma de mau contato ou emissor instável. A base calibrada existe, mas não é
 *   confiável.
 * - "WARN:S1_LIMIAR_INATINGIVEL" (ou "S2_..."): o limiar de bloqueio calculado
 *   (base + margemBloqueado) passou de limiteSeguroADC, perto demais do teto do ADC
 *   (1023) -- mesmo uma esfera bloqueando 100% o feixe pode nunca alcançar esse número.
 *   Sintoma de sinal fraco (emissor não iluminando o receptor de verdade): foi assim que
 *   a gente descobriu que o emissor do sensor 1 não estava realmente acendendo, só
 *   olhando a leitura "livre" manualmente -- esse aviso pega isso sozinho, sem precisar
 *   religar o debug de LEITURA.
 */

#include <Servo.h>

// Cada sensor (chaminé) tem seu próprio par emissor/receptor, seus próprios limiares
// (calibrados sozinhos, ver calibrarSensor()) e seu próprio estado de detecção -- os
// sensores não sabem nada um do outro, só dividem o mesmo servo (ver atualizarServo()).
struct Sensor {
  int pinoEmissor;
  int pinoReceptor;
  const char *nome;             // só identifica o sensor nos avisos (ex: "S1")
  const char *mensagemDeteccao;
  int limiarBloqueado;
  int limiarLivre;
  bool feixeBloqueado;
  unsigned long marcaDeteccao;
  unsigned long marcaInicioBloqueio;  // millis() de quando o feixe ficou bloqueado -- usado pra estimar quantas esferas passaram, ver duracaoTransitoUmaEsfera
  unsigned long marcaFimBloqueio;     // millis() de quando o feixe voltou a ficar livre -- usado pela proteção cruzada, ver pausaCruzadaMs
  bool avisoRuido;              // preenchido por calibrarSensor(), lido só em setup()
  bool avisoLimiarAlto;         // preenchido por calibrarSensor(), lido só em setup()
  int leituraPico;              // maior leitura durante o bloqueio atual
  unsigned int ruidosIgnorados; // picos descartados desde o último resumo, ver imprimirResumoRuido()
  int maiorPicoRuido;           // maior leitura entre os ruídos descartados desde o último resumo
  unsigned long maiorDuracaoRuido;
};

Sensor sensores[2] = {
  { 8, A0, "S1", "BALL_DETECTED",          0, 0, false, 0, 0, 0, false, false, 0, 0, 0, 0 },  // chaminé normal
  { 7, A1, "S2", "BALL_DETECTED_FIREBALL", 0, 0, false, 0, 0, 0, false, false, 0, 0, 0, 0 },  // chaminé da fornalha (foguinho)
};

// Os picos de ruído (ver duracaoMinimaBloqueio) chegam a vários por segundo. Logar cada um
// enchia o buffer da serial (9600 baud, ~1ms por caractere) e travava o loop() esperando
// ele esvaziar -- e um loop travado no meio de um pico infla a duração medida, fazendo o
// ruído passar pelo filtro como se fosse esfera. Por isso os picos são só contados e
// resumidos numa linha a cada intervaloResumoRuidoMs.
const unsigned long intervaloResumoRuidoMs = 2000;
unsigned long marcaUltimoResumoRuido = 0;

const int pinoServo = 9;

// Ver "Calibração automática" no cabeçalho. Os limiares ficam dentro de cada Sensor,
// calculados em calibrarSensor(); estas duas margens valem para os dois sensores.
// Era 100 por um teste, mas isso fez o sensor disparar sozinho (BLOQUEOU sem nenhuma
// esfera -- o ruído de base cruzava o limiar). Voltou pro valor estável de antes. O
// problema de jogadas rápidas ficarem só em "QUASE" (ver histórico abaixo) continua sem
// solução segura ainda -- baixar a margem sem checar o ruído de base primeiro não é a
// forma certa de resolver isso.
const int margemBloqueado = 150;
const int margemLivre = 60;       // volta a considerar "livre" quando cair a esse tanto acima do "livre" medido no boot

// Mitigação de interferência entre os dois sensores: já visto nos logs o S1 subir perto
// do próprio limiar bem na hora em que o S2 detectava (e vice-versa) -- os dois pares
// ficam próximos o suficiente pra vazar luz/ruído elétrico um no outro. O jeito
// definitivo é isolamento físico (cada par no seu próprio cano opaco, como o modelo do
// Printables já previa). Enquanto isso, ignora um sensor enquanto o OUTRO estiver
// bloqueado e por mais pausaCruzadaMs depois -- reduz "uma esfera disparando as duas
// chaminés", ao custo de não conseguir detectar as duas chaminés ao mesmo tempo, bem
// exatamente no mesmo instante (cenário raro: alguém jogando nas duas juntas).
const unsigned long pausaCruzadaMs = 150;

// Se as duas bases calibradas ficarem mais perto que isso uma da outra, é sinal de que
// um dos receptores pode estar com o fio solto (ver "Proteção contra fio solto" no
// cabeçalho) -- os valores normais dos dois sensores costumam ficar bem mais afastados
// que isso quando estão ligados de verdade a pares emissor/receptor diferentes.
const int margemBaseSuspeita = 15;

// Se as amostras da calibração variarem mais que isso entre si, o sensor está instável
// (fio com mau contato, emissor piscando, etc.) -- a calibração ainda roda normalmente,
// mas o valor "livre" medido não é confiável. Maior que o ruído normal de um ADC (na
// casa de poucas unidades), bem menor que uma oscilação de verdade entre dois patamares.
const int margemRuidoMaximo = 80;

// Se o limiar de bloqueio calculado passar disso, ele fica perto demais do teto do ADC
// (1023) pra ser alcançável de verdade -- sintoma de sinal fraco (emissor não
// iluminando o receptor de verdade), não de margem errada.
const int limiteSeguroADC = 1000;

// Estimativa de quantas esferas passaram juntas, pela DURAÇÃO que o feixe fica
// bloqueado (não dá pra "contar" objetos com um sensor de feixe único -- só dá pra medir
// por quanto tempo ele ficou bloqueado e estimar a partir disso). Se o bloqueio durar
// muito mais que o esperado pra uma esfera só, assume que passou mais de uma e manda a
// mensagem de detecção esse tanto de vezes.
//
// duracaoTransitoUmaEsfera PRECISA ser calibrado na bancada: solte uma esfera sozinha
// várias vezes e veja quanto apareceu em "DEBUG:S1_LIVROU duracaoBloqueio=..." -- ajusta
// esse valor pra ficar perto da média observada (um pouco abaixo da média é mais seguro
// que um pouco acima, pra não precisar de muito mais que o dobro do tempo real pra
// contar como "duas").
// ATENÇÃO: valor baixo demais aqui faz uma esfera SOZINHA ser contada como 2 ou 3 (já
// aconteceu: 15ms, calibrado só com 2 amostras, fez 1 esfera soltar 3 barris -- qualquer
// esfera sozinha com trânsito um pouco mais lento que as 2 amostras originais já
// dividia errado). Por segurança, voltou pra um valor bem mais alto, que praticamente
// nunca conta uma esfera sozinha como mais de uma -- então por enquanto o caso de duas
// esferas coladas volta a contar como "1" (sem solução ainda), mas pelo menos não quebra
// o caso normal. Só baixar de novo depois de juntar BEM mais amostras de esfera sozinha
// (não só 2) via "DEBUG:S1_LIVROU duracaoBloqueio=...".
const unsigned long duracaoTransitoUmaEsfera = 300;  // ms -- NÃO baixar sem calibração robusta

// Filtro de ruído elétrico: nos testes apareceram picos de 0-1ms nos dois sensores, com a
// leitura saltando de ~45 pra 190-215 (mal passando do limiarBloqueado) e voltando,
// gerando barris falsos. O pico vem do 5V compartilhado com o servo (ver
// pausaSensorAposServoMs); a solução definitiva é a fonte dedicada pro servo.
// Duração sozinha não basta: uma esfera caindo rápido também cruza o feixe em poucos ms.
// Então um bloqueio conta como esfera se durar pelo menos duracaoMinimaBloqueio OU se a
// leitura subir pelo menos margemPicoEsfera acima do limiarBloqueado (esfera bloqueia o
// feixe de verdade, ruído mal passa do limiar). Calibrar pelos valores "pico=" e
// "duracaoBloqueio=" do log _LIVROU (esferas) e do resumo _RUIDOS_IGNORADOS (ruído).
const unsigned long duracaoMinimaBloqueio = 5;  // ms
const int margemPicoEsfera = 100;

// Limite de segurança: nunca estima mais que isso de uma vez, mesmo que o bloqueio dure
// um tempo anormalmente longo (ex: alguém parou a mão na frente do sensor).
const int maximoEsferasPorPassagem = 3;

// Os dois parâmetros abaixo controlam a liberação de UMA esfera por vez (~15mm de
// diâmetro), sem deixar a próxima escapar atrás dela. O código não controla a velocidade
// de giro do motor em si (isso é característica física do servo, fixa) -- só controla
// até onde ele gira e por quanto tempo fica aberto. Os dois precisam ser calibrados na
// bancada, testando com esferas de verdade; os valores abaixo são só ponto de partida:
//
// - anguloLiberado: quanto menor o curso (diferença pra anguloTravado), mais rápido é o
//   ciclo completo de abrir+fechar, porque o servo tem menos distância física pra
//   percorrer nos dois sentidos. Gire só o suficiente pra abrir um vão um pouco maior
//   que 15mm -- não precisa ir até 90° se um curso menor já libera a esfera.
// - tempoLiberado: tempo que o servo fica na posição aberta antes de já mandar fechar
//   (a volta em si também leva um tempinho de deslocamento, que soma depois disso).
//   Curto demais: a esfera não tem tempo de cair antes do servo já estar voltando.
//   Longo demais: dá tempo da esfera seguinte também escapar atrás da primeira.
//   Comece baixo (valor atual) e vá subindo de 20-30ms por vez até a esfera passar de
//   forma confiável; se nesse ponto já estiver passando mais de uma, o problema passa a
//   ser o curso (anguloLiberado) grande demais, não o tempo.
// Valores achados na calibração manual (servo_bringup.ino, com a boca do mecanismo
// observada ao vivo): 150° trava/segura a esfera em espera, 30° libera. São só 120° de
// curso entre os dois -- a relação de engrenagem do mecanismo (ver Hardware/Arduino/
// README.md) que faz esse curso do servo corresponder ao giro de 120° do cilindro.
const int anguloTravado = 150;
const int anguloLiberado = 30;

// Atenção: tempoLiberado precisa ser maior que o tempo real que o servo leva pra
// PERCORRER os 120° inteiros (de anguloTravado até anguloLiberado) com a engrenagem e a
// esfera no meio do caminho -- se for curto demais, o código já manda fechar antes do
// servo chegar no 30° de verdade, e a abertura real fica pequena demais pra esfera cair
// (foi exatamente isso que aconteceu com 150ms). Comece alto (valor atual, 400ms) pra
// confirmar que o giro completa, e só depois vá DIMINUINDO de 30-50ms por vez até achar
// o menor valor que ainda deixa passar uma esfera de forma confiável -- os logs
// DEBUG:SERVO_ABRIU/FECHOU com millis() ajudam a medir o tempo real percorrido.
const unsigned long tempoLiberado = 400;  // ms que o servo fica na posição "liberado" -- AJUSTAR (comece alto, desça com cuidado)

// Tempo mínimo que o servo fica em anguloTravado antes de poder abrir de novo. Sem isso,
// com várias liberações na fila, o código mandava fechar e, poucos ms depois, abrir de
// novo: o servo invertia no meio do caminho ("engasgava"), o cilindro não voltava a parar
// na posição de receber e a próxima esfera ficava retida. Precisa cobrir a volta inteira
// do servo (os 120°) mais o tempo da próxima esfera assentar no encaixe do cilindro.
// Calibrar na bancada com rajadas de RELEASE_BALL (tecla de teste no SerialBallCommunication):
// comece alto (valor atual) e vá DIMINUINDO de 50ms por vez enquanto todas as esferas
// continuarem saindo uma por vez. O log DEBUG:SERVO_ABRIU mostra "fechadoPor=" pra medir.
const unsigned long tempoMinimoFechado = 600;  // ms -- AJUSTAR (comece alto, desça com cuidado)

// Antes disso virar uma estimativa por duração (ver duracaoTransitoUmaEsfera acima),
// esse cooldown servia pra não contar a MESMA esfera várias vezes caso ela demorasse
// pra atravessar -- hoje isso já é resolvido pela duração do bloqueio, então o cooldown
// só precisa proteger contra ruído bem no instante da transição (bem mais curto que
// antes, senão volta a descartar uma segunda esfera legítima chegando logo depois).
const unsigned long cooldownDeteccao = 150; // ms mínimos entre duas detecções do mesmo sensor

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
unsigned long marcaFechamentoServo = 0;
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

  for (int i = 0; i < 2; i++) {
    if (sensores[i].avisoRuido) {
      Serial.print("WARN:");
      Serial.print(sensores[i].nome);
      Serial.println("_RUIDOSO");
    }
    if (sensores[i].avisoLimiarAlto) {
      Serial.print("WARN:");
      Serial.print(sensores[i].nome);
      Serial.println("_LIMIAR_INATINGIVEL");
    }
  }
}

// Mede a leitura "livre" do sensor (várias amostras, com o caminho desobstruído) e
// calcula os dois limiares dele em cima disso. Retorna a base medida (usada só pra
// comparar os dois sensores e detectar fio solto, ver margemBaseSuspeita). Também marca
// em sensor.avisoRuido/avisoLimiarAlto se algo parecer errado, pra setup() avisar depois
// do READY.
int calibrarSensor(Sensor &sensor) {
  const int amostras = 20;
  long soma = 0;
  int minimo = 1023;
  int maximo = 0;

  for (int i = 0; i < amostras; i++) {
    int leitura = analogRead(sensor.pinoReceptor);
    soma += leitura;
    minimo = min(minimo, leitura);
    maximo = max(maximo, leitura);
    delay(5);
  }

  int baseLivre = soma / amostras;
  sensor.limiarBloqueado = baseLivre + margemBloqueado;
  sensor.limiarLivre = baseLivre + margemLivre;
  sensor.avisoRuido = (maximo - minimo) > margemRuidoMaximo;
  sensor.avisoLimiarAlto = sensor.limiarBloqueado > limiteSeguroADC;

  return baseLivre;
}

void loop() {
  lerComandosSerial();

  // Debug -- religar pra acompanhar as duas leituras ao vivo (ex: pra conferir se a
  // calibração automática do boot ficou razoável, ou ajustar margemBloqueado/
  // margemLivre). O prefixo "LEITURA:" faz o Unity mostrar isso de forma legível em vez
  // de "mensagem desconhecida" (ver SerialBallCommunication.HandleMessage).
  // Serial.print("LEITURA:S1=");
  // Serial.print(analogRead(sensores[0].pinoReceptor));
  // Serial.print(",S2=");
  // Serial.println(analogRead(sensores[1].pinoReceptor));

  verificarSensor(sensores[0], sensores[1]);
  verificarSensor(sensores[1], sensores[0]);
  atualizarServo();    // processa a fila de liberações pendentes, uma de cada vez
  imprimirResumoRuido();
}

void imprimirResumoRuido() {
  if (millis() - marcaUltimoResumoRuido < intervaloResumoRuidoMs) {
    return;
  }
  marcaUltimoResumoRuido = millis();

  for (int i = 0; i < 2; i++) {
    if (sensores[i].ruidosIgnorados > 0) {
      Serial.print("DEBUG:");
      Serial.print(sensores[i].nome);
      Serial.print("_RUIDOS_IGNORADOS=");
      Serial.print(sensores[i].ruidosIgnorados);
      Serial.print(" maiorPico=");
      Serial.print(sensores[i].maiorPicoRuido);
      Serial.print(" maiorDuracao=");
      Serial.print(sensores[i].maiorDuracaoRuido);
      Serial.print(" limiar=");
      Serial.println(sensores[i].limiarBloqueado);
      sensores[i].ruidosIgnorados = 0;
      sensores[i].maiorPicoRuido = 0;
      sensores[i].maiorDuracaoRuido = 0;
    }
  }
}

void verificarSensor(Sensor &sensor, Sensor &outroSensor) {
  // Ignora os sensores enquanto o servo está aberto e por pausaSensorAposServoMs depois
  // de qualquer movimento dele (abrir OU fechar) -- é quando a tensão costuma cair.
  if (estadoServo == ABERTO || (millis() - marcaUltimoMovimentoServo) < pausaSensorAposServoMs) {
    return;
  }

  // Proteção cruzada contra interferência entre os dois sensores (ver pausaCruzadaMs).
  // Ignora esse sensor enquanto o OUTRO estiver bloqueado, e por mais um tempinho depois.
  if (outroSensor.feixeBloqueado || (millis() - outroSensor.marcaFimBloqueio) < pausaCruzadaMs) {
    return;
  }

  int leitura = analogRead(sensor.pinoReceptor);

  // Histerese: só considera "ficou bloqueado" acima de limiarBloqueado, e só volta a
  // considerar "livre" abaixo de limiarLivre. Entre os dois, mantém o estado anterior,
  // então ruído da leitura perto da borda não conta como uma nova transição.
  if (!sensor.feixeBloqueado && leitura > sensor.limiarBloqueado) {
    sensor.feixeBloqueado = true;
    sensor.marcaInicioBloqueio = millis();
    sensor.leituraPico = leitura;

    // Sem log aqui: com os picos de ruído, essa transição acontece várias vezes por
    // segundo (ver intervaloResumoRuidoMs). A esfera de verdade já aparece no "_LIVROU".
  } else if (sensor.feixeBloqueado && leitura >= sensor.limiarLivre) {
    if (leitura > sensor.leituraPico) {
      sensor.leituraPico = leitura;
    }
  } else if (sensor.feixeBloqueado && leitura < sensor.limiarLivre) {
    sensor.feixeBloqueado = false;

    // A mensagem de detecção sai AQUI (quando o feixe volta a ficar livre), não no
    // instante em que bloqueou -- precisamos saber por quanto tempo ficou bloqueado pra
    // estimar quantas esferas passaram (ver duracaoTransitoUmaEsfera). O atraso disso é
    // só o tempo de trânsito de uma esfera (curto), não afeta o jogo de forma perceptível.
    unsigned long duracaoBloqueio = millis() - sensor.marcaInicioBloqueio;

    // Ruído não conta como detecção nem aciona a proteção cruzada: com picos frequentes,
    // marcar marcaFimBloqueio aqui deixaria o OUTRO sensor surdo boa parte do tempo.
    bool pareceEsfera = duracaoBloqueio >= duracaoMinimaBloqueio ||
                        sensor.leituraPico >= sensor.limiarBloqueado + margemPicoEsfera;
    if (!pareceEsfera) {
      sensor.ruidosIgnorados++;
      sensor.maiorPicoRuido = max(sensor.maiorPicoRuido, sensor.leituraPico);
      sensor.maiorDuracaoRuido = max(sensor.maiorDuracaoRuido, duracaoBloqueio);
      return;
    }

    sensor.marcaFimBloqueio = millis(); // usado pela proteção cruzada do OUTRO sensor
    int esferasEstimadas = duracaoBloqueio / duracaoTransitoUmaEsfera;
    if (esferasEstimadas < 1) esferasEstimadas = 1;
    if (esferasEstimadas > maximoEsferasPorPassagem) esferasEstimadas = maximoEsferasPorPassagem;

    Serial.print("DEBUG:");
    Serial.print(sensor.nome);
    Serial.print("_LIVROU leitura=");
    Serial.print(leitura);
    Serial.print(" pico=");
    Serial.print(sensor.leituraPico);
    Serial.print(" limiar=");
    Serial.print(sensor.limiarBloqueado);
    Serial.print(" duracaoBloqueio=");
    Serial.print(duracaoBloqueio);
    Serial.print(" esferasEstimadas=");
    Serial.println(esferasEstimadas);

    bool podeDetectar = (millis() - sensor.marcaDeteccao) > cooldownDeteccao;
    if (podeDetectar) {
      for (int i = 0; i < esferasEstimadas; i++) {
        Serial.println(sensor.mensagemDeteccao);
      }
      sensor.marcaDeteccao = millis();
    }
  }
}

void atualizarServo() {
  unsigned long tempoFechado = millis() - marcaFechamentoServo;

  if (estadoServo == FECHADO && liberacoesPendentes > 0 && tempoFechado >= tempoMinimoFechado) {
    meuServo.write(anguloLiberado);
    estadoServo = ABERTO;
    marcaAberturaServo = millis();
    marcaUltimoMovimentoServo = millis();
    liberacoesPendentes--;

    // Debug -- confirma que o código chegou a mandar o comando pro servo (meuServo.write),
    // separado de o motor ter respondido de verdade ou não (isso só se vê olhando o
    // servo). Se esse log aparecer e o servo não se mover, é elétrico/mecânico, não código.
    // O millis() ajuda a medir o tempo real entre abrir e fechar enquanto calibra
    // tempoLiberado -- é só subtrair os dois valores que aparecerem no Console.
    Serial.print("DEBUG:SERVO_ABRIU angulo=");
    Serial.print(anguloLiberado);
    Serial.print(" liberacoesRestantes=");
    Serial.print(liberacoesPendentes);
    Serial.print(" fechadoPor=");
    Serial.print(tempoFechado);
    Serial.print(" millis=");
    Serial.println(marcaUltimoMovimentoServo);
  } else if (estadoServo == ABERTO && millis() - marcaAberturaServo >= tempoLiberado) {
    meuServo.write(anguloTravado);
    estadoServo = FECHADO;
    marcaFechamentoServo = millis();
    marcaUltimoMovimentoServo = millis();

    Serial.print("DEBUG:SERVO_FECHOU angulo=");
    Serial.print(anguloTravado);
    Serial.print(" millis=");
    Serial.println(marcaUltimoMovimentoServo);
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
    Serial.print("DEBUG:CMD_RELEASE_BALL recebido, liberacoesPendentes=");
    Serial.println(liberacoesPendentes);
  }
  // Qualquer outro comando é ignorado.
}
