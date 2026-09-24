# Camada de Comunicação

Ponte entre a Lógica de Jogo e a fonte de esferas físicas (Arduino Uno + sensores IR +
servos) — ou, enquanto o hardware não está pronto/conectado, um simulador por teclado.

Existem **duas chaminés**, cada uma com seu próprio sensor de esfera:

- **Chaminé normal** → dispara `OnNormalBallDetected` → o `Spawner` (`LogicaDeJogo/`) cria um barril comum.
- **Chaminé da fornalha** → dispara `OnFireballBallDetected` → o `FireballSpawner` (`LogicaDeJogo/`) cria o barril (e, no primeiro lançamento, o foguinho).

A **liberação de esfera é única e compartilhada** entre as duas chaminés: quando qualquer
barril sai da tela (`BarrelExitZone.OnBarrelExited`), libera-se uma esfera física
pendente — não importa de qual chaminé ela veio nem qual barril foi. É por isso que
`SendReleaseBall()` não tem parâmetro de chaminé.

## Arquivos

- **`IBallCommunication.cs`** — contrato comum: `OnNormalBallDetected`, `OnFireballBallDetected`, `SendReleaseBall()`.
- **`MockBallCommunication.cs`** — simulador por teclado, usado hoje no lugar do hardware. Sem timer, sem spawn automático: cada chaminé só "recebe uma esfera" quando a tecla configurada é pressionada (padrão: `B` para a chaminé normal, `F` para a da fornalha). Mantém a mesma regra do hardware final — sem esfera, sem barril.
- **`BallReleaseBridge.cs`** — liga `BarrelExitZone.OnBarrelExited` a `SendReleaseBall()`. Fica separado do `Spawner`/`FireballSpawner` de propósito: se cada um escutasse a saída de barril por conta própria, cada barril liberaria duas esferas em vez de uma.
- **`SerialBallCommunication.cs`** — implementação real via `System.IO.Ports.SerialPort`, falando com o sketch em `Hardware/Arduino/sensor_servo_serial/` por USB. Lê a serial numa thread separada (uma fila drena as mensagens no `Update`, porque a API do Unity só pode ser chamada da thread principal) e fecha a porta em `OnDestroy`/`OnApplicationQuit`. Só existe hardware montado pra **uma** chaminé até agora — toda mensagem `BALL_DETECTED` dispara `OnNormalBallDetected` (chaminé normal); `OnFireballBallDetected` ainda não é disparado por falta do segundo sensor.

## Protocolo serial (Unity ↔ Arduino)

Uma mensagem por linha, terminada em `\n`:

| Direção | Mensagem | Quando |
|---|---|---|
| Arduino → Unity | `READY` | ao ligar/resetar |
| Arduino → Unity | `BALL_DETECTED` | esfera passou pelo sensor |
| Unity → Arduino | `RELEASE_BALL` | enfileira uma liberação do servo |

Detecção e liberação são independentes: várias esferas seguidas geram várias
`BALL_DETECTED` sem precisar de `RELEASE_BALL` entre elas, e cada `RELEASE_BALL` recebido
entra numa fila no firmware (não se perde mesmo se chegarem vários em sequência rápida).

## Como ligar no Editor

**Com o Mock (sem hardware):**
1. Um GameObject com `MockBallCommunication` (e, no mesmo objeto, `BallReleaseBridge` — ele encontra o componente de comunicação sozinho via `GetComponent`).
2. No `Spawner` (objeto "Barrel Spawner"), arraste esse GameObject para o campo `Communication Source`.
3. No `FireballSpawner` (objeto "Furnace_FireballSpawner"), o mesmo.

**Com o Arduino real:** troque `MockBallCommunication` por `SerialBallCommunication` no
mesmo GameObject, configure `Port Name` (ver Gerenciador de Dispositivos) e `Baud Rate`
(9600), e arraste esse GameObject nos mesmos três campos. Nada muda em
`Spawner`/`FireballSpawner`, porque os dois só conhecem a interface `IBallCommunication`.
Feche o Monitor Serial da Arduino IDE antes de dar Play — as duas coisas não conseguem
abrir a mesma porta COM ao mesmo tempo.
