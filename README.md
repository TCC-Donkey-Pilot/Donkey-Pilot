# 🚢 Donkey Pilot

> Releitura multijogador assimétrica do clássico de arcade *Donkey Kong* (1981), ambientada na estética monocromática *rubber hose* de *Steamboat Willie* (1928) e mediada por uma **Interface Tangível de Usuário (TUI)**.

<!-- Sugestão: adicione aqui a foto do protótipo final em operação (ex.: docs/prototipo_final_operacao.jpg) -->
<!-- ![Protótipo funcional do Donkey Pilot em operação](docs/prototipo_final_operacao.jpg) -->

---

## 📖 Sobre o Projeto

O **Donkey Pilot** é um sistema ciberfísico desenvolvido como **Trabalho de Conclusão de Curso (TCC)** em **Engenharia de Software** na **Universidade de Brasília (UnB) — Faculdade de Ciências e Tecnologias em Engenharia (FCTE)**.

O projeto expande a jogabilidade clássica de plataforma 2D para além da tela tradicional: enquanto um jogador controla o protagonista no ambiente digital com um *arcade stick*, o outro atua como antagonista manipulando **esferas físicas impressas em 3D** inseridas em duas chaminés acopladas ao topo de um monitor vertical (`4:5`).

### 👥 Dinâmica Assimétrica (2 Jogadores)

| Papel | Personagem | Interface | Objetivo e Mecânicas |
| :--- | :--- | :--- | :--- |
| **Jogador 1** | **Tico** *(ratinho)* | *Arcade stick* físico (`RP2040` USB) ou teclado | Escalar rampas inclinadas, subir escadas, atravessar elevadores móveis e saltar obstáculos até alcançar o topo do barco (3 vidas). |
| **Jogador 2** | **Cano** *(gato capitão)* | **Interface Tangível (TUI)** — duas chaminés 3D acopladas ao monitor | Inserir esferas físicas (~20 mm) nas chaminés para lançar obstáculos virtuais e zerar as 3 vidas de Tico. |

* **Chaminé 1 (`A0`):** lança barris comuns a partir do topo da fase.
* **Chaminé 2 (`A1`):** lança barris pela fornalha com **35% de probabilidade** de instanciar também o inimigo autônomo *Fireball*.
* **Sincronização física 1:1:** cada esfera inserida fica mecanicamente retida no mecanismo até que um barril deixe a área jogável na tela, momento em que a *Unity* envia `RELEASE_BALL` e o servomotor devolve uma esfera ao Jogador 2.

### 🏆 Sistema de Pontuação

* **Temporizador de Bônus:** inicia em `5000` pontos e decresce `100` pontos a cada `2,5 s` (fixando-se em `0000` sem eliminar o jogador). Ao fim da partida, o saldo restante é convertido na proporção `1:1` para o placar do vencedor.
* **Jogador 1 (Tico):** `+100` pontos por obstáculo saltado, `+300` pontos por múltiplos obstáculos alinhados no mesmo pulo + bônus restante na vitória.
* **Jogador 2 (Cano):** `+250` pontos por vida retirada do Jogador 1 + bônus restante na vitória (barris lançados são exibidos apenas como métrica informativa, evitando *spam*).

---

## 🛠️ Tecnologias Utilizadas

### Software
* **Engine:** Unity `6.5` (`6000.5.6f1`) com C# e **Universal Render Pipeline (URP)**
* **Renderização:** `Pixel Perfect Camera` (`256×320 px`, proporção vertical `4:5`, `16 PPU`)
* **Comunicação Serial:** `System.IO.Ports.SerialPort` (perfil `.NET Framework`)
* **Arte e Animação:** Aseprite (*pixel art* monocromática em estética *rubber hose* anos 1920)
* **Áudio:** `AudioManager` orientado a eventos (padrão *Observer*), com SFX sobrepostos (`PlayOneShot`) e trilha sonora com aceleração progressiva em tempo real

### Hardware e Fabricação Digital
* **Microcontrolador (TUI):** Arduino Uno R3 (`9600 baud` via USB serial)
* **Sensores:** 2 pares discretos de LED emissor + receptor infravermelho (*break-beam*), com resistores de `330 Ω` (emissores) e divisores de tensão de `10 kΩ` (receptores nas portas `A0` e `A1`)
* **Atuador:** Servomotor `HXT900` (pino digital `9`) acoplado a cilindro rotativo compartilhado de curso angular `120°` (`150°` travado / `30°` liberado, abertura de `400 ms`)
* **Controle do Jogador 1:** *Arcade stick* customizado impresso em 3D com placa controladora baseada em **Raspberry Pi Pico (`RP2040`)**
* **Modelagem e Impressão 3D:** Autodesk Fusion 360 + Bambu Lab P1S (estrutura modular em 3 peças encaixáveis + esferas de ~20 mm)

---

## 🏗️ Arquitetura de Software (`Unity`)

O código segue uma arquitetura modular em **quatro camadas desacopladas** + **módulo de suporte de nível**:

```text
Assets/Scripts/
├── Entrada/        # PlayerInput.cs — leitura isolada dos comandos do Jogador 1
├── Comunicacao/    # IBallCommunication, SerialBallCommunication, MockBallCommunication, BallReleaseBridge
├── LogicaDeJogo/   # Player, PlayerHealth, Barrel, Fireball, Elevator, BarrelExitZone, GameManager, PlayerScoreJumpDetector
├── Apresentacao/   # PlayerAnimator, BarrelAnimator, DonkeyKongAnimator, GameHUD, AudioManager
└── Nivel/          # PlatformGrid, LadderGrid, ElevatorShaft, SolidGround (+ extensões de Editor)
```

O contrato `IBallCommunication` aplica o Princípio da Inversão de Dependência, permitindo alternar entre o hardware real (`SerialBallCommunication`) e o modo simulado por teclado (`MockBallCommunication`) sem alterar a lógica de jogo.

---

## 🔌 Protocolo de Comunicação Serial (`9600 baud`)

| Direção | Mensagem | Significado |
| :--- | :--- | :--- |
| `Arduino → Unity` | `READY` | Microcontrolador inicializado e sensores IR autocalibrados |
| `Arduino → Unity` | `BALL_DETECTED` | Esfera detectada na Chaminé 1 (barril comum) |
| `Arduino → Unity` | `BALL_DETECTED_FIREBALL` | Esfera detectada na Chaminé 2 (barril pela fornalha + 35% de chance de *Fireball*) |
| `Arduino → Unity` | `WARN:<código>` | Alerta de autodiagnóstico do *firmware* (ruído ou limiar anômalo) |
| `Unity → Arduino` | `RELEASE_BALL` | Comando para o servomotor girar o cilindro e devolver 1 esfera |

---

## ▶️ Como Executar

### Pré-requisitos
* **Unity `6000.5.6f1`** (Unity 6.5) com suporte a Windows Standalone
* **Git LFS** instalado (para baixar corretamente os *sprites* e recursos binários)
* *(Opcional, para uso com a TUI física)* **Arduino IDE** e placa **Arduino Uno R3** com o circuito das chaminés conectado via USB

### Passo a passo
1. Clone o repositório com Git LFS ativo:
   ```bash
   git lfs install
   git clone https://github.com/TCC-Donkey-Pilot/Donkey-Pilot.git
   ```
2. Abra o projeto no **Unity Hub** usando a versão `6000.5.6f1`.
3. Verifique em `Project Settings → Player → Other Settings` se **Api Compatibility Level** está definido como **`.NET Framework`** (necessário para `System.IO.Ports`).
4. Confirme a ordem das cenas em **Build Profiles / EditorBuildSettings**:
   `TitleScene` → `InstructionsScene` → `LoadingScene` → `MainScene`.
5. Escolha o modo de execução na cena `MainScene`:
   * **Com hardware real (TUI):** mantenha `SerialBallCommunication` ativo e configure a porta serial (`COMx`) correspondente ao Arduino (`DtrEnable` e `RtsEnable` já são habilitados automaticamente).
   * **Sem hardware físico (modo teste):** utilize `MockBallCommunication` para emular a inserção de esferas nas duas chaminés diretamente pelo teclado.

---

## 📜 Créditos e Licenças de Terceiros

### Modelos 3D Adaptados
* **Mecanismo de liberação por cilindro rotativo (`120°`):** adaptado de **DotNetWorker** (2018), [*Marble ball release mechanism cylinder version*](https://www.printables.com/model/267886-marble-ball-release-mechanism-cylinder-version) (Printables) — licença **Creative Commons Attribution 4.0 International (CC BY 4.0)**.
* **Carcaça do controle *arcade stick*:** adaptada de **ZMG3D** (2026), [*Commodore Inspired Retro Arcade Controller (No AMS)*](https://makerworld.com/pt/models/3288083-commodore-inspired-retro-arcade-controller-no-ams) (MakerWorld).

### Trilha Sonora
* **Menus (`bgm_menu_distressed.mp3`):**
  > *"Fig Leaf Rag - distressed"* Kevin MacLeod (incompetech.com) — composição original de Scott Joplin (1908, domínio público). Licensed under [Creative Commons: By Attribution 4.0 License](http://creativecommons.org/licenses/by/4.0/). *(Modificação: normalização de volume para `-18 dBFS RMS`.)*
* **Gameplay (`bgm_gameplay_distressed.mp3`):**
  > *"Circus Brass Orchestra"* por `top_sue` (Pixabay ID `629062`, [Pixabay Music](https://pixabay.com/music/)) — **Pixabay Content License** (*Royalty-Free*). *(Modificações: filtro retrô distressed anos 1920, normalização para `-16,5 dBFS RMS` e aceleração progressiva em tempo real via `AudioManager`.)*

---

## 🎓 Autoria e Orientação

* **Autores:** Alexandre Lema Xavier Junior & Pedro Lopes da Cunha
* **Orientador:** Prof. Me. Eduardo Gabriel Queiroz Palmeira
* **Instituição:** Universidade de Brasília (UnB) — Faculdade de Ciências e Tecnologias em Engenharia (FCTE), 2026
