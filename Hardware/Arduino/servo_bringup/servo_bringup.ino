#include <Servo.h>

Servo meuServo;

void setup() {
  meuServo.attach(9);
  Serial.begin(9600);
  meuServo.write(90);   // começa no meio
  delay(1000);
}

void loop() {
  // Vai devagar de 10° até 170°
  Serial.println("Indo de 10 para 170 graus");
  for (int angulo = 10; angulo <= 170; angulo++) {
    meuServo.write(angulo);
    delay(15);
  }
  delay(1000);

  // Volta devagar de 170° até 10°
  Serial.println("Voltando de 170 para 10 graus");
  for (int angulo = 170; angulo >= 10; angulo--) {
    meuServo.write(angulo);
    delay(15);
  }
  delay(1000);

  // Teste do movimento do mecanismo: 120° de diferença
  Serial.println("Movimento do mecanismo: 30 -> 150 -> 30");
  meuServo.write(30);
  delay(1000);
  meuServo.write(150);
  delay(1000);
  meuServo.write(30);
  delay(1000);
}