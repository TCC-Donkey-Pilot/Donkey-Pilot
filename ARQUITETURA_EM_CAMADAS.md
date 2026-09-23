# Organização do código — Arquitetura em Camadas (TCC1/TCC2)

Este documento descreve como `Assets/Scripts/` está organizado depois da refatoração feita nas branches `refactor/*`, e qual a função de cada arquivo. A ideia é que qualquer pessoa (incluindo você daqui a alguns meses) consiga abrir essa pasta e entender rapidamente onde mexer quando precisar alterar alguma coisa.

A organização segue as 4 camadas descritas no relatório do TCC1 — Entrada, Comunicação, Lógica de Jogo, Apresentação —, mais uma quinta pasta (`Nivel/`) para ferramentas de construção do cenário, que não são "camada de arquitetura" no sentido do TCC, mas também não fazem sentido espalhadas entre as outras quatro.

```
Assets/Scripts/
├── Entrada/
│   └── PlayerInput.cs
├── Comunicacao/
│   └── (vazia por enquanto — ver README dentro da pasta)
├── LogicaDeJogo/
│   ├── Player.cs
│   ├── PlayerHealth.cs
│   ├── Barrel.cs
│   ├── DonkeyKong.cs
│   ├── Spawner.cs
│   ├── BarrelExitZone.cs
│   ├── Elevator.cs
│   ├── MovingPlatform.cs
│   ├── Fireball.cs
│   └── FireballSpawner.cs
├── Apresentacao/
│   ├── PlayerAnimator.cs
│   ├── DonkeyKongAnimator.cs
│   ├── BarrelAnimator.cs
│   └── FireballAnimator.cs
└── Nivel/
    ├── PlatformGrid.cs
    ├── LadderGrid.cs
    ├── PlatformRollDirection.cs
    ├── ElevatorShaft.cs
    ├── SolidGround.cs
    └── Editor/
        ├── PlatformGridEditor.cs
        ├── LadderGridEditor.cs
        ├── ElevatorShaftEditor.cs
        └── PlatformConverter.cs
```

---

## Entrada

**`PlayerInput.cs`** — única responsabilidade: ler `Input.GetAxis`/`Input.GetButtonDown` a cada frame e expor isso como `Horizontal`, `Vertical`, `JumpPressed`. Não sabe nada sobre física, animação ou regras do jogo. Pensado desde já pro multiplayer: um segundo jogador humano vai usar outra instância deste componente, configurada com outros nomes de eixo no Input Manager, sem duplicar nenhuma lógica.

## Comunicação

Pasta reservada pra Fase 6 do plano de refatoração — a ponte com o microcontrolador (esfera física detectada por sensor óptico → mensagem serial → evento no jogo). Ainda não existe nenhum arquivo aqui porque o hardware do TCC2 ainda não foi construído; o design já está pronto (`IBallCommunication`/`MockBallCommunication`/`SerialBallCommunication`, entregues no chat) e só depende de implementar quando o Arduino existir. Detalhes no README dentro da própria pasta.

## Lógica de Jogo

**`Player.cs`** — hoje é, na prática, o "PlayerMovement": cuida só de física e movimento do Mario (andar, pular, escalar escada, detecção de chão/escada via raycast, e o mecanismo de plataforma "só por cima" feito em código com `Physics2D.IgnoreCollision`, no lugar do `Platform Effector 2D`, que não estava se comportando de forma confiável nas instâncias manuais do `Platform.prefab`). Expõe `Freeze()`/`Unfreeze()` e `ResetToStart()` pra quem precisar travar/reposicionar o Mario, sem saber o motivo.

**`PlayerHealth.cs`** — detecta a colisão com barril e foguinho (Fireball) e comanda a reação inteira (congelar, piscar, invencibilidade temporária, reset de posição), delegando a parte física pro `Player` e a parte visual pro `PlayerAnimator`.

**`Barrel.cs`** — só física e comportamento do barril: rolamento sobre as plataformas, chance de descer por escadas, detecção de chão por raycast (mesma razão do `Player.cs`: eventos de colisão eram pouco confiáveis com dezenas de instâncias manuais de `Platform.prefab` encostadas). Não sabe mais nada sobre sprite — essa parte foi extraída pro `BarrelAnimator.cs`.

**`DonkeyKong.cs`** — escuta o evento `Spawner.OnBarrelSpawned` e manda o `DonkeyKongAnimator` tocar a animação de arremesso. Não sabe nada sobre sprites.

**`Spawner.cs`** — gera os barris periodicamente e expõe `OnBarrelSpawned`, sem conhecer quem reage a isso (hoje o DK; futuramente também vai ser o gatilho de quando a Comunicação existir).

**`BarrelExitZone.cs`** — zona invisível abaixo da câmera que detecta quando um barril sai da tela, incrementa `ExitedCount` e dispara o evento estático `OnBarrelExited`. Já é o ponto de conexão pronto pra, no futuro, avisar o hardware que a esfera física correspondente pode ser liberada.

**`Elevator.cs`** — cria as plataformas do elevador (instâncias do `Platform.prefab`, só em Play), faz elas andarem pela corda no sentido do campo `direction` (Descendo/Subindo) e voltarem pro começo do percurso quando chegam no motor do outro lado. Também detecta o esmagamento e avisa o `PlayerHealth.HandleCrushed()`:
- **Descendo:** o Mario está em pé em cima de um motor e encostando na plataforma (cabeça ou lateral) ao mesmo tempo.
- **Subindo:** o Mario está em pé em cima da plataforma e a cabeça dele encosta no motor de cima ao mesmo tempo.

Prefabs prontos: `Elevator.prefab` (descendo) e `ElevatorUp.prefab` (subindo). Os limites do percurso vêm do `ElevatorShaft.cs`, no mesmo GameObject.

**`MovingPlatform.cs`** — marcador colocado em plataformas que se movem, com a velocidade atual delas. O `Player.cs` soma essa velocidade ao movimento do Mario enquanto ele está em pé em cima, pra ele não descolar da plataforma.

**`Fireball.cs`** — física e tomada de decisão autônoma do foguinho (IA): patrulha nas plataformas com velocidade aumentada, inversão de sentido ao detectar beiradas (não cai para fora do mapa) e paredes, alta imprevisibilidade com viradas aleatórias frequentes, subida e descida de escadas com proteção anti-travamento. Notifica `FireballAnimator` sobre o estado visual.

**`FireballSpawner.cs`** — controla o ponto de lançamento na fornalha de carvão (fogueira): ao teclar `F`, lança um barril e, no primeiro lançamento, instancia o foguinho junto ao barril. Sem spawn automático temporizado.

## Apresentação

**`PlayerAnimator.cs`** — decide qual sprite do Mario mostrar (parado/correndo/pulando/escalando/piscando por choque), a partir do estado que o `Player.cs`/`PlayerHealth.cs` empurram via `SetState()`/`BlinkHitFrame()`/etc. Não conhece input, física nem regra de jogo.

**`DonkeyKongAnimator.cs`** — mesma ideia, só que pro DK: `idleSprite`/`throwSprites` e a coroutine de animação. Só sabe tocar `PlayThrowAnimation()`.

**`BarrelAnimator.cs`** — cicla o `rollSprites` do barril e `ladderSprites` na descida de escada.

**`FireballAnimator.cs`** — cicla os sprites da chama no chão (`fireSprites`) e os sprites de escalada de escada (`ladderSprites`), espelhando a orientação conforme a direção horizontal informada pelo `Fireball.cs`.

## Nivel

Scripts de **construção/geração do cenário** — não são gameplay em si, por isso não se encaixam nas 4 camadas do TCC. Continuam ativos e em uso, coexistindo com a abordagem mais recente de posicionar `Platform.prefab` manualmente peça por peça:

**`PlatformGrid.cs`** — gera proceduralmente uma plataforma inclinada "pixel perfect" (vigas retas + `EdgeCollider2D` liso + `PlatformEffector2D`), mesmo com o objeto pai rotacionado. Ainda usado por um pequeno grupo de plataformas "especiais"/compostas na cena (confirmado: presente em `Level1.unity` e `Sandbox_Pixel_Size.unity`) — a maioria das outras ~53 plataformas do nível atual são instâncias manuais de `Platform.prefab` e não passam por este script.

**`LadderGrid.cs`** — gera a escada com `SpriteRenderer` em modo Tiled e `BoxCollider2D` do tamanho certo. Usado pelo `Ladder.prefab` — ou seja, toda escada do jogo depende deste script. Continua sendo a forma padrão de criar escadas.

**`PlatformRollDirection.cs`** — não gera nada sozinho; é um "marcador" que força manualmente a direção de rolagem dos barris numa plataforma específica (`Auto`/`Left`/`Right`), lido pelo `Barrel.cs` (Lógica de Jogo). Existe porque, nas instâncias manuais de `Platform.prefab`, uma rotação pequena só de ajuste visual nem sempre indica a direção real de rolagem esperada ali.

**`ElevatorShaft.cs`** — monta o visual do poço do elevador: motor no topo (`dk_sprites_104`), o mesmo motor espelhado na base e a corda entre eles (sem collider). As peças são filhos gerados e não salvos na cena (a corda é um sprite criado em código). Os motores têm collider sólido (layer Ground + `SolidGround`), a corda não tem collider. Expõe `TravelTopY`/`TravelBottomY` e `MotorColliders` pro `Elevator.cs`. Usado pelo `Elevator.prefab`.

**`SolidGround.cs`** — marcador pra um collider do layer Ground que deve ser sólido por todos os lados. O `Player.cs` pula esses colliders na lógica de plataforma "só por cima", então o Mario pisa, bate a cabeça e se choca pelas laterais. Usado nos motores do elevador.

**`Editor/PlatformGridEditor.cs`**, **`Editor/LadderGridEditor.cs`** e **`Editor/ElevatorShaftEditor.cs`** — alças visuais no Scene View (arrastar pra mudar largura/inclinação da plataforma, altura da escada ou altura do poço do elevador) pros três scripts acima. Só existem em tempo de Editor, não entram na build.

**`Editor/PlatformConverter.cs`** — ferramenta de menu (`Tools > Donkey Kong > ...`) pra converter objetos antigos em `PlatformGrid`/`LadderGrid` e mesclar plataformas adjacentes. Foi pensada pro fluxo antigo, de plataformas únicas e compridas geradas via `PlatformGrid` — hoje que o nível principal usa instâncias pequenas e manuais de `Platform.prefab` (pra encaixar no background do professor), esse conversor tende a ser usado com bem menos frequência do que antes. Não atrapalha ficar no projeto (é só um menu, não roda sozinho), mas vale saber que ele não reflete mais o fluxo de trabalho atual — pode ser útil de novo só se algum dia vocês voltarem a gerar plataformas longas via `PlatformGrid` em vez de posicionar `Platform.prefab` manualmente.

---

## Observação à parte (fora do escopo de scripts, mas vale registrar)

As Build Settings do projeto (`Tools > Build Settings`) hoje listam só `Assets/Scenes/Level1.unity` como cena de build. Todo o trabalho recente de reposicionamento de plataformas pro novo background aconteceu em `Assets/Scenes/Sandboxes/Sandbox_Pixel_Size.unity`. Se `Level1.unity` for uma versão mais antiga da fase (sem o novo background/plataformas), vale conferir isso antes de gerar qualquer build final — senão o build sai com o layout antigo mesmo com o código todo atualizado.

---

## Resumo rápido (o que fica onde, quando bater a dúvida)

| Se você precisa mexer em... | Vai em... |
|---|---|
| Teclas/eixos que o jogador aperta | `Entrada/PlayerInput.cs` |
| Andar, pular, escalar, colisão com plataforma | `LogicaDeJogo/Player.cs` |
| Congelar/piscar/resetar ao levar barrilada | `LogicaDeJogo/PlayerHealth.cs` |
| Rolamento do barril, descida por escada | `LogicaDeJogo/Barrel.cs` |
| Quando/como o DK arremessa | `LogicaDeJogo/DonkeyKong.cs` |
| De quanto em quanto tempo nasce um barril | `LogicaDeJogo/Spawner.cs` |
| O que acontece quando o barril some da tela | `LogicaDeJogo/BarrelExitZone.cs` |
| Sentido (subindo/descendo), velocidade/quantidade de plataformas do elevador, esmagamento | `LogicaDeJogo/Elevator.cs` |
| Altura/visual do poço do elevador (motores e corda) | `Nivel/ElevatorShaft.cs` |
| Qual sprite o Mario/DK/barril está mostrando | `Apresentacao/*Animator.cs` |
| Layout físico de uma plataforma/escada (gerada) | `Nivel/PlatformGrid.cs` / `Nivel/LadderGrid.cs` |
| Forçar a direção do barril numa plataforma específica | `Nivel/PlatformRollDirection.cs` |
| Ferramentas de menu do Editor pra cenário | `Nivel/Editor/*` |
| Esfera física / microcontrolador (ainda não existe) | `Comunicacao/` (ver README) |
