#include <Servo.h>

Servo meuServo;

// Se o horn foi encaixado "de cabeça pra baixo" em relação ao que o mecanismo precisa,
// o sentido físico do giro fica invertido comparado com o número que a gente manda.
// Com inverterDirecao = true, o que seria "0" passa a apontar pro lado onde "180"
// apontava antes (e vice-versa) -- sem precisar desmontar nada. Troque pra false pra
// voltar ao comportamento normal. O número que aparece no Serial já é o valor real
// mandado pro servo (depois da inversão), então é esse mesmo que entra no código final.
const bool inverterDirecao = true;

int aplicarInversao(int angulo) {
  return inverterDirecao ? (180 - angulo) : angulo;
}

void setup() {
  meuServo.attach(9);
  Serial.begin(9600);
  meuServo.write(aplicarInversao(90));   // começa no meio
  delay(1000);
}

void loop() {
  // Vai devagar de 0° até 180° (valores lógicos -- o que é realmente mandado pro servo
  // já passa por aplicarInversao antes). O MÁXIMO absoluto que um servo comum aceita
  // (nem toda unidade chega exatamente nos dois extremos sem forçar, então observe se
  // ele trava/zune perto de uma ponta; se travar antes de chegar lá, o curso real dessa
  // unidade é menor que 180). Imprime o valor JÁ REAL (pós-inversão) a cada passo --
  // observe a boca do mecanismo enquanto isso e anote o número que aparecer no exato
  // instante em que ela abre/fecha de verdade; esse número já é o que entra direto no
  // código final.
  Serial.println("Indo de 0 para 180 graus (logico)");
  for (int angulo = 0; angulo <= 180; angulo++) {
    int comando = aplicarInversao(angulo);
    meuServo.write(comando);
    Serial.println(comando);
    delay(15);
  }
  delay(1000);

  // Volta devagar de 180° até 0°, mesma ideia
  Serial.println("Voltando de 180 para 0 graus (logico)");
  for (int angulo = 180; angulo >= 0; angulo--) {
    int comando = aplicarInversao(angulo);
    meuServo.write(comando);
    Serial.println(comando);
    delay(15);
  }
  delay(1000);

  // Teste do movimento do mecanismo: 120° de diferença (valores lógicos)
  Serial.println("Movimento do mecanismo: 30 -> 150 -> 30 (logico)");
  meuServo.write(aplicarInversao(30));
  delay(1000);
  meuServo.write(aplicarInversao(150));
  delay(1000);
  meuServo.write(aplicarInversao(30));
  delay(1000);
}