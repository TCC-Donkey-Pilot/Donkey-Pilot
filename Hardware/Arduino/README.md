# Hardware/Arduino

Sketches do Arduino Uno, fora de `Assets/` de propósito — o Unity tentaria importar cada
`.ino` como asset e geraria `.meta` inútil pra eles. Continuam sendo editados e gravados
na placa pela Arduino IDE normalmente; só ficam versionados neste repositório.

O nome da pasta de cada sketch precisa bater com o nome do `.ino` (exigência da própria
Arduino IDE).

## Sketches

- **`sensor_servo_serial/`** — sketch atual, integrado com o Unity. Detecta esferas nos
  dois sensores IR (um por chaminé) e avisa o jogo pela serial (`BALL_DETECTED`/
  `BALL_DETECTED_FIREBALL`); só abre o servo quando o Unity manda (`RELEASE_BALL`), depois
  que o barril correspondente sai da tela. Protocolo e detalhes no cabeçalho do próprio
  arquivo e em `Assets/Scripts/Comunicacao/README.md`.

Os sketches de bring-up isolado (servo sozinho, sensor sozinho, sensor+servo sem
integração com o Unity) ficaram só no `guia-testes-hardware-donkey-pilot.md` da Fase 1 —
não foram versionados aqui porque eram só validação de componente, não o comportamento
final.

## Pinagem (Arduino Uno)

| Função | Pino |
|---|---|
| Emissor IR do sensor 1 (chaminé normal) | 8 (saída, sempre HIGH) |
| Receptor IR do sensor 1 | A0 |
| Emissor IR do sensor 2 (chaminé da fornalha / foguinho) | 7 (saída, sempre HIGH) |
| Receptor IR do sensor 2 | A1 |
| Servo (sinal) — único, compartilhado pelas duas chaminés | 9 |

Cada emissor tem um resistor de 330Ω em série. Cada receptor tem um resistor de 10kΩ para
o 5V, com o nó entre eles indo para o pino analógico. Leitura: número baixo = feixe livre,
número alto = esfera bloqueando (0–1023) — vale para os dois sensores. Os limiares não são
fixos no código: cada sensor se calibra sozinho no boot (ver cabeçalho do `.ino`).
