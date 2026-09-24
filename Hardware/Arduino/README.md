# Hardware/Arduino

Sketches do Arduino Uno, fora de `Assets/` de propósito — o Unity tentaria importar cada
`.ino` como asset e geraria `.meta` inútil pra eles. Continuam sendo editados e gravados
na placa pela Arduino IDE normalmente; só ficam versionados neste repositório.

O nome da pasta de cada sketch precisa bater com o nome do `.ino` (exigência da própria
Arduino IDE).

## Sketches

- **`sensor_servo_serial/`** — sketch atual, integrado com o Unity. Detecta a esfera no
  sensor IR e avisa o jogo pela serial (`BALL_DETECTED`); só abre o servo quando o Unity
  manda (`RELEASE_BALL`), depois que o barril correspondente sai da tela. Protocolo e
  detalhes no cabeçalho do próprio arquivo e em `Assets/Scripts/Comunicacao/README.md`.

Os sketches de bring-up isolado (servo sozinho, sensor sozinho, sensor+servo sem
integração com o Unity) ficaram só no `guia-testes-hardware-donkey-pilot.md` da Fase 1 —
não foram versionados aqui porque eram só validação de componente, não o comportamento
final.
