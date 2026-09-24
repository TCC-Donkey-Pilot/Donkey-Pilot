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
- **`SerialBallCommunication.cs`** *(ainda não implementada)* — implementação real via `System.IO.Ports.SerialPort`, um Arduino Uno por USB. Depende de mudar o Api Compatibility Level do projeto para .NET Framework (`System.IO.Ports` não existe em .NET Standard 2.1, que é o nível atual) e de ler a serial numa thread separada (a API do Unity só pode ser chamada da thread principal).

## Como ligar no Editor

1. Um GameObject com `MockBallCommunication` (e, no mesmo objeto, `BallReleaseBridge` — ele encontra o `MockBallCommunication` sozinho via `GetComponent`).
2. No `Spawner` (objeto "Barrel Spawner"), arraste esse GameObject para o campo `Communication Source`.
3. No `FireballSpawner` (objeto "Furnace_FireballSpawner"), o mesmo.

Quando `SerialBallCommunication` existir, ela troca de lugar com o `MockBallCommunication`
nesses três campos — nada mais muda em `Spawner`/`FireballSpawner`, porque os dois só
conhecem a interface `IBallCommunication`.
