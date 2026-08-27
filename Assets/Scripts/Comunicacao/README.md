# Camada de Comunicação — ainda não implementada

Esta pasta é o destino reservado da Fase 6 do plano de refatoração (`plano-refatoracao-arquitetura.md` / `plano-comunicacao-microcontrolador.md`, entregues no chat do TCC).

Quando o hardware (microcontrolador + sensor óptico) existir, os arquivos abaixo entram aqui:

- `IBallCommunication.cs` — contrato comum (`event Action OnBallDetected; void SendReleaseBall();`).
- `MockBallCommunication.cs` — simulador usado hoje no lugar do hardware (mantém o comportamento atual de spawn automático de barril, útil pros testes de multiplayer).
- `SerialBallCommunication.cs` — implementação real via `System.IO.Ports.SerialPort`, seguindo o protocolo do TCC1 (`BALL_DETECTED` / `RELEASE_BALL`).

Até lá, o `Spawner.cs` (em `LogicaDeJogo/`) continua gerando barris sozinho por timer, e o `BarrelExitZone.cs` já expõe o evento estático `OnBarrelExited` — esse é o ponto de conexão pronto pra quando `SendReleaseBall()` precisar ser chamado.
