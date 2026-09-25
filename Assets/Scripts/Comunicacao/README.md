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
- **`SerialBallCommunication.cs`** — implementação real via `System.IO.Ports.SerialPort`, falando com o sketch em `Hardware/Arduino/sensor_servo_serial/` por USB. Lê a serial numa thread separada (uma fila drena as mensagens no `Update`, porque a API do Unity só pode ser chamada da thread principal) e fecha a porta em `OnDestroy`/`OnApplicationQuit`. As duas chaminés já têm sensor físico: `BALL_DETECTED` dispara `OnNormalBallDetected`, `BALL_DETECTED_FIREBALL` dispara `OnFireballBallDetected`.

## Protocolo serial (Unity ↔ Arduino)

Uma mensagem por linha, terminada em `\n`:

| Direção | Mensagem | Quando |
|---|---|---|
| Arduino → Unity | `READY` | ao ligar/resetar |
| Arduino → Unity | `BALL_DETECTED` | esfera passou pelo sensor da chaminé normal |
| Arduino → Unity | `BALL_DETECTED_FIREBALL` | esfera passou pelo sensor da chaminé da fornalha |
| Arduino → Unity | `WARN:...` | aviso do firmware (ex: `WARN:A1_SUSPEITO`, possível fio de receptor solto) |
| Unity → Arduino | `RELEASE_BALL` | enfileira uma liberação do servo (único, compartilhado pelas duas chaminés) |

Detecção e liberação são independentes: várias esferas seguidas (na mesma chaminé ou em
chaminés diferentes) geram várias mensagens de detecção sem precisar de `RELEASE_BALL`
entre elas, e cada `RELEASE_BALL` recebido entra numa fila no firmware (não se perde
mesmo se chegarem vários em sequência rápida).

## Como ligar no Editor

A cena tem dois GameObjects nessa área:

- **"BallComunication"** — `MockBallCommunication` (simulador por teclado) e
  `BallReleaseBridge`, para testar sem nenhum hardware.
- **"Arduino"** — só o `SerialBallCommunication`, sozinho no próprio GameObject. Fica
  separado do "BallComunication" de propósito: como os dois campos que apontam pra ele
  (`Spawner.Communication Source` e `FireballSpawner.Communication Source`) são do tipo
  genérico `MonoBehaviour`, ter mais de um script de comunicação no mesmo objeto deixa
  ambíguo qual componente um arrastar-e-soltar do objeto inteiro vai resolver. Com um
  componente só por objeto, arrastar o GameObject funciona sem ambiguidade. (Já aconteceu
  desse componente ficar duplicado sem querer entre os dois objetos — se a porta serial
  começar a falhar com "Acesso negado" do nada, confira se não voltou a acontecer.)

**Testar com o Mock (sem hardware):** arraste o GameObject **"BallComunication"** para o
campo `Communication Source` do `Spawner` (objeto "Barrel Spawner") e do `FireballSpawner`
(objeto "Furnace_FireballSpawner").

**Testar com o Arduino real:** configure `Port Name` (ver Gerenciador de Dispositivos) e
`Baud Rate` (9600) no `SerialBallCommunication`, no GameObject **"Arduino"**, e arraste
esse GameObject nos mesmos dois campos (`Spawner` e `FireballSpawner`). Nada muda no
código dos spawners, porque os dois só conhecem a interface `IBallCommunication`. Feche o
Monitor Serial da Arduino IDE antes de dar Play — as duas coisas não conseguem abrir a
mesma porta COM ao mesmo tempo.
