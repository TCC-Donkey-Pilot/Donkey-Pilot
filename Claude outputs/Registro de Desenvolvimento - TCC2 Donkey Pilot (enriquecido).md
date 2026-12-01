# Registro de Desenvolvimento — TCC2 Donkey Pilot

**Donkey Pilot: Uma Releitura de um Clássico de Arcade Utilizando Interfaces Tangíveis**
Alexandre Júnior e Pedro Lopes da Cunha — Orientação: Prof. Me. Eduardo Palmeira (UnB)

> Nota sobre este documento: esta versão agrega duas fontes. A primeira é o registro de desenvolvimento gerado em outra conversa (focada majoritariamente na camada de Comunicação/hardware: bring-up de sensores, servo motor e protocolo serial). A segunda é o trabalho de Lógica de Jogo, Apresentação, produção de assets e gerenciamento de projeto realizado nesta conversa. O conteúdo foi reorganizado segundo o esqueleto do TCC2 definido com o orientador, com a linguagem ajustada para o tempo passado ("foi feito") onde aplicável, já que agora se trata de relato do que foi executado, e não mais de planejamento futuro.

---

## 1. Introdução

### 1.3 Revisão dos Objetivos
*(Deixar por último, conforme orientação do professor — a revisão final dos objetivos específicos deve ser feita somente depois que o restante do corpo do TCC2 estiver consolidado, para garantir que os objetivos reflitam com precisão o que foi efetivamente entregue.)*

### 1.4 Revisão dos trabalhos do Sérgio (referência de cronograma)
*(Pendente — revisar a estrutura/cronograma de referência do Sérgio antes de finalizar esta seção.)*

### 1.5 Atualização geral da Introdução
*(Deixar por último, junto com 1.3 — depende do conteúdo final das seções 3 a 7.)*

---

## 2. Referencial Teórico

Sem alterações de conteúdo em relação ao TCC1 neste ciclo de desenvolvimento. Nenhuma nova referência teórica foi incorporada durante o trabalho prático relatado abaixo; esta seção permanece a ser revisada/expandida separadamente, se necessário, à luz da experiência prática adquirida (ex.: literatura sobre interfaces tangíveis aplicada aos resultados observados no bring-up de hardware).

---

## 3. Metodologia

A metodologia de desenvolvimento adotada na fase prática (TCC2) seguiu um processo iterativo, dividido por frente de trabalho (hardware/Comunicação e software/Lógica de Jogo), mas unificado por um conjunto comum de práticas:

- **Desenvolvimento orientado a branches**: cada funcionalidade ou correção foi implementada em uma branch própria, com prefixo indicando o tipo de mudança (`feature/`, `fix/`, `refactor/`, `config/`), integrada posteriormente à branch `develop` via Pull Request no repositório GitHub (`AlexandreLJr/Donkey-Kong---Pixel-Perfect`).
- **Descrição padronizada de PR**: toda Pull Request foi documentada em Markdown com as seções fixas `## Resumo`, `## O que foi feito` e `## Como testar`, garantindo rastreabilidade do que foi alterado e como validar cada entrega.
- **Validação incremental e correção por ciclos de feedback**: tanto no hardware quanto no software, mudanças foram implementadas em etapas pequenas e validadas uma a uma antes de avançar. No hardware, isso significou validar cada componente isoladamente (servo sozinho, depois sensor sozinho, depois sensor+emissor) antes de integrá-los. No software, correções de comportamento (como a animação do barril nas escadas) foram ajustadas em mais de uma rodada, a partir de feedback direto sobre o resultado visual obtido, até chegar ao comportamento esperado.
- **Primazia da arquitetura em camadas estabelecida**: toda implementação de Lógica de Jogo e Apresentação respeitou a arquitetura em quatro camadas definida para o projeto (Entrada, Comunicação, Lógica de Jogo, Apresentação — detalhada na seção 3.5), e o padrão de comunicação unidirecional Lógica → Apresentação via métodos públicos, nunca o inverso.
- **Gestão de cronograma em paralelo**: o cronograma do projeto (Notion) foi mantido alinhado ao progresso real, com revisões cruzadas periódicas entre o que estava formalmente planejado (Apêndice B do TCC1 — requisitos RF01–RF24 e RNF01–RNF11) e o que de fato foi implementado a cada sprint.

### 3.3.2 Ajuste de tempo verbal
Esta subseção (e trechos equivalentes ao longo do corpo do texto herdados do TCC1) devem ser revisados para converter descrições no futuro ("será implementado", "pretende-se utilizar") para o passado ("foi implementado", "utilizou-se"), uma vez que as atividades descritas nesta fase já foram executadas e relatadas nas seções 4 e 5 abaixo.

### 3.5 Componentes (atualizado)

**Software**
- Unity 6 (projeto 2D), C#.
- Controle de versão: Git + GitHub, com Git LFS para arquivos binários de imagem (`*.png`), conforme `.gitattributes` do repositório.
- Gerenciamento de cronograma: Notion (página "Cronograma Pedro Lopes Gay TCC2", com Tabela Sintética de Sprints, Histórico de Sprints Realizadas, Detalhamento das Sprints Futuras, Matriz de Rastreabilidade de Requisitos vs. Sprints e Matriz de Riscos).
- Gerenciamento de tarefas: Todoist (projeto "TCC").

**Hardware**
- Arduino (Uno/Nano).
- 2× pares emissor/receptor infravermelho (módulos "Keyes"), um por chaminé, operando por detecção de interrupção de feixe ("break-beam").
- Resistor de 330Ω em série com cada emissor; resistor de 10kΩ em cada receptor, formando divisor de tensão para leitura analógica.
- Servo motor (SG90/HXT900), acionando um mecanismo de liberação único e compartilhado entre as duas chaminés, via cilindro rotativo/trem de engrenagens.
- Mecanismo de liberação físico impresso em 3D, adaptado do modelo "Marble Ball Release Mechanism" (Printables).
- Esferas de alumínio, ~15–25mm de diâmetro.
- Comunicação serial via USB, 9600 baud.

---

## 4. Proposta / Especificação

### 4.1 Especificação do protocolo serial Arduino ↔ Unity
Definiu-se um protocolo textual simples, de uma linha por mensagem:

| Direção | Mensagem | Significado |
|---|---|---|
| Arduino → Unity | `READY` | Arduino inicializado e calibrado, pronto para operar |
| Arduino → Unity | `BALL_DETECTED` | Passagem de esfera comum detectada em um dos sensores |
| Arduino → Unity | `BALL_DETECTED_FIREBALL` | Passagem de esfera associada ao evento de "foguinho" detectada |
| Arduino → Unity | `WARN:<código>` | Alerta de autodiagnóstico (ver 5.2) |
| Unity → Arduino | `RELEASE_BALL` | Comando para acionar o servo e liberar uma esfera (mecanismo único, compartilhado) |

### 4.2 Especificação da arquitetura de software (camadas)
Mantida e reforçada ao longo do TCC2 a arquitetura em 4 camadas, com fronteiras estritas de responsabilidade:

- **Entrada** (`Assets/Scripts/Entrada/`): leitura pura de input (ex.: `PlayerInput.cs`) — não decide nada de regra de jogo.
- **Comunicação** (`Assets/Scripts/Comunicacao/`): interface com o hardware físico (Arduino), isolando o resto do jogo do protocolo serial.
- **Lógica de Jogo** (`Assets/Scripts/LogicaDeJogo/`): toda física e regra de jogo (`Player.cs`, `PlayerHealth.cs`, `Barrel.cs`, `DonkeyKong.cs`, `Spawner.cs`, `BarrelExitZone.cs`, `FireballSpawner.cs`).
- **Apresentação** (`Assets/Scripts/Apresentacao/`): exclusivamente sprite/animação (`PlayerAnimator.cs`, `DonkeyKongAnimator.cs`, `BarrelAnimator.cs`), nunca lendo o estado do jogo por conta própria — apenas reagindo a chamadas públicas feitas pela camada de Lógica.

### 4.3 Especificação dos assets visuais
Sprite sheet único (`dk_sprites.png`, Sprite Mode "Multiple", 240 sprites individuais) reutilizando temporariamente os sprites originais do Donkey Kong (1981), com plano definido para substituição futura pelos sprites oficiais do jogo quando disponibilizados pelo orientador, preservando nomes/IDs de sprite para não quebrar referências de prefabs/cenas já existentes.

---

## 5. Desenvolvimento (TCC2)

### 5.1 Camada de Comunicação e Hardware (bring-up)

**Contexto:** nenhum dos autores tinha experiência prévia com eletrônica; todo o processo de bring-up foi conduzido do zero, validando cada componente isoladamente antes de qualquer integração com o Unity.

**Componentes em mãos:** Arduino Uno/Nano; servo HXT900 (equivalente ao SG90); módulo receptor infravermelho "Keyes" (peça metálica redonda com lente); módulo emissor infravermelho "Keyes" (LED transparente).

**Progresso de validação:**
1. **Servo:** validado isoladamente com a biblioteca `Servo.h`, alternando entre dois ângulos — funcionando corretamente.
2. **Sensor receptor isolado:** testado no pino digital correspondente; leitura inconclusiva inicialmente (travada em estado constante). Diagnóstico: o módulo receptor depende de um emissor infravermelho posicionado de frente para ele — não possui emissor embutido.
3. **Drivers do Arduino:** necessidade de reinstalação/instalação manual (incluindo driver CH340, no caso de placas clone) para reconhecimento correto da porta COM.

**Incidente — queima do módulo emissor:** durante a investigação do sensor, o pino de sinal do emissor foi ligado diretamente ao trilho de 5V da protoboard (contornando o pino digital do Arduino), presumindo que o resistor already presente na placa limitaria a corrente suficientemente. A suposição estava incorreta e o LED queimou.
**Lição de segurança registrada para todo o projeto:** nunca ligar um LED (com ou sem resistor embutido na placa) diretamente a um trilho de 5V sem um resistor externo em série (recomendado 220–330Ω) confirmado — válido tanto para ligação direta ao rail de 5V quanto, por precaução, via pino digital do Arduino.

**Pinagem mapeada:**
- Receptor: `G`→GND, `R`→5V, `Y`→pino digital 2.
- Emissor (módulo de reposição): `S`→pino digital livre (ex.: 8, para não conflitar com sensor=2 ou servo=9), pino do meio→não usado, `-`→GND, sempre com resistor em série no fio de sinal.

**Integração e calibração (etapa concluída):**
- Os dois pares emissor/receptor (um por chaminé) foram integrados ao sketch único do Arduino, junto com o servo.
- Implementada **autocalibração dos limiares dos sensores no boot** (`calibrarSensor()`), eliminando a necessidade de recalibração manual a cada execução.
- Implementado **autodiagnóstico serial**, com mensagens de alerta específicas: `WARN:A1_SUSPEITO`, `WARN:S1_RUIDOSO`, `WARN:S1_LIMIAR_INATINGIVEL`, permitindo identificar sensores com comportamento anômalo (ruído, limiar inatingível) sem precisar de osciloscópio.
- Ângulos do servo calibrados: `anguloTravado = 150°` (mecanismo travado, sem liberar esfera) e `anguloLiberado = 30°` (mecanismo liberado).
- `cooldownDeteccao` reduzido de 1000ms para 150ms, para resposta mais responsiva à passagem de esferas.
- Mitigação de interferência cruzada entre os dois sensores implementada no firmware (os dois pares operando próximos um do outro inicialmente geravam leituras cruzadas espúrias).

**Camada de Comunicação (Unity):** implementada a interface `IBallCommunication`, com duas implementações:
- `SerialBallCommunication` — comunicação real via `System.IO.Ports.SerialPort` (exigiu alternar o Unity API Compatibility Level de .NET Standard 2.1 para .NET Framework, e habilitar explicitamente `DtrEnable`/`RtsEnable`, que não vêm habilitados por padrão).
- `MockBallCommunication` — implementação simulada, para testes de lógica de jogo sem depender do Arduino físico conectado.
- `BallReleaseBridge` — ponte entre a camada de Lógica de Jogo (evento `BarrelExitZone.OnBarrelExited`) e o comando serial `RELEASE_BALL`.

**Garantia crítica estabelecida e validada (ver 5.2):** o evento `OnBarrelExited`, que aciona a liberação física de uma esfera, é disparado **exclusivamente** quando um barril (`Barrel`) é detectado saindo do nível — nunca quando é o próprio Mario que cai no mesmo vão. Essa separação foi implementada e confirmada no código de `BarrelExitZone.cs` (ver 5.2), garantindo que a lógica de hardware nunca seja acionada incorretamente por uma derrota do jogador.

### 5.2 Camada de Lógica de Jogo e Apresentação — correções e novas mecânicas

**Correção de bug de pulo (duplo aperto de espaço):** identificado que o pulo exigia dois apertos consecutivos da barra de espaço para registrar o primeiro. Causa raiz: ordem de execução indefinida do Unity entre `Player.Update()` e `PlayerInput.Update()` — a leitura de input podia ocorrer depois da verificação de pulo no mesmo frame. Corrigido com o atributo `[DefaultExecutionOrder(-100)]` em `PlayerInput.cs`, garantindo que a leitura de input sempre ocorra antes da lógica do jogador.

**Correção de bug de pulo na ponta da escada:** o pulo não funcionava quando o personagem estava parado na extremidade de uma escada, pois a condição de pulo exigia `grounded == true`, nem sempre geometricamente confiável nesse ponto. Corrigido em `Player.cs` com `bool canJumpHere = grounded || restingAtLadderEnd;`, liberando também os estados `onLadder`/`restingAtLadderEnd` ao executar o pulo.

**`feature/reset-queda` (mergeada):** implementada a regra de que o Mario, ao cair no mesmo vão para onde os barris são direcionados ao "saírem de tela" (zona monitorada por `BarrelExitZone`), perde a vida da mesma forma que ao ser atingido por um barril (congelamento, piscar, reset de posição, invencibilidade temporária).
- `BarrelExitZone.OnTriggerEnter2D` passou a detectar também o Player (via `PlayerHealth`), com os dois caminhos — barril e jogador — totalmente independentes entre si (o caminho do barril sempre retorna antes de qualquer verificação do jogador, e vice-versa).
- Em `PlayerHealth.cs`, a rotina `BarrelHitRoutine` foi renomeada para `HitStunRoutine` (reaproveitada por ambos os casos) e foi criado o método público `HandleFallOutOfBounds()`, chamado pela `BarrelExitZone` quando é o Player quem cai, respeitando o mesmo guard de estado (`isStunned || isInvulnerable`) já usado pelo caminho de dano por barril.
- **Confirmado e validado explicitamente**: essa mudança não interfere na contagem de barris nem no disparo de `OnBarrelExited` — a detecção de queda do jogador e a detecção de saída de barril são tratadas por ramos de código totalmente separados dentro do mesmo trigger, nunca compartilhando estado.

**`fix/barril` — animação de descida por escada (mergeada via PR #15):** adicionada uma animação própria para o barril enquanto desce por uma escada, distinta da animação de rolagem usada em plataformas e quedas.
- Em `BarrelAnimator.cs`, foram adicionados `rollSprites` (usados tanto ao rolar em plataforma quanto durante a queda — a animação de rolagem permanece ativa durante toda a queda) e `ladderSprites` (2 sprites, usados exclusivamente enquanto `descendingLadder` é verdadeiro), controlados por um novo método público `SetDescendingLadder(bool)`.
- Em `Barrel.cs`, adicionada referência privada ao `BarrelAnimator` (via `Awake()`), com chamadas a `SetDescendingLadder(true)`/`SetDescendingLadder(false)` nos pontos correspondentes de início/fim da descida pela escada — nenhuma outra lógica do barril foi alterada.
- **Processo iterativo de correção:** a primeira versão implementada congelava a animação de rolagem durante quedas de plataforma (por uma leitura inicial mais restritiva do pedido). Avaliado visualmente, esse comportamento ficou estranho ("barris congelados" no ar) e foi revertido a pedido, mantendo a animação de rolagem ativa também durante a queda — único ajuste reaproveitado da primeira versão foi a lógica específica de `ladderSprites` para a escada.

### 5.3 Produção de assets visuais

**Preparo do sprite sheet (`dk_sprites.png`) para ampliação artística futura:** como o desenho de cada sprite usa atualmente toda a área do seu retângulo, qualquer ampliação futura do desenho (quando os sprites oficiais chegarem, ou para retrabalho artístico do sprite temporário atual) invadiria o sprite vizinho. Foi adicionado 8px de padding transparente entre todos os sprites e nas bordas da folha.
- Processo: extração dos 240 retângulos de sprite exatos a partir do próprio arquivo `.meta` do Unity (fonte confiável, em vez de detecção visual/CV, que se mostrou pouco confiável em testes preliminares), reagrupamento em ~31 linhas por posição vertical, reempacotamento com 8px de espaçamento (alinhado pela base/"pés" de cada sprite), gerando uma nova imagem de 411×781 (original: 252×526).
- Apenas as posições (`x`, `y`) de cada sprite foram alteradas no `.meta`; nome, `spriteID`, `internalID`, pivot, alignment e border de cada um dos 240 sprites foram preservados integralmente, garantindo que nenhuma referência existente em prefabs ou cenas fosse quebrada. Validação feita pixel a pixel numa amostra dos sprites reempacotados.
- **Incidente e recuperação:** durante o processo, o arquivo original (pré-padding) foi excluído por engano. Foi restaurado a partir de uma cópia em cache da sessão anterior (bytes idênticos), e 5 prefabs (`DonkeyKong.prefab`, `Ladder.prefab`, `Mario.prefab`, `Platform.prefab`, `barrel.prefab`) foram revertidos via `git checkout`.
- **Lição técnica registrada:** o projeto usa Git LFS para arquivos `*.png` (`.gitattributes`). Rodar `git checkout`/`restore`/`reset` sobre arquivos `.png` num ambiente sem o `git-lfs` instalado é arriscado — pode substituir a imagem real por um ponteiro LFS quebrado em vez do conteúdo binário. Regra adotada desde então: sempre confirmar que `git lfs` está funcional antes de rodar esses comandos sobre PNGs; para restaurar um PNG, preferir copiar os bytes reais de um cache/backup em vez de depender de comandos git. Arquivos de texto puro (prefabs, scripts, `.meta`) seguem seguros via `git checkout` normal.
- **Pendente:** ampliação artística do desenho de cada sprite dentro do espaço extra criado pelo padding — trabalho manual, ainda não realizado.

### 5.4 Gerenciamento de projeto e processo

- **Cronograma (Notion):** realizada revisão cruzada entre o Apêndice B do TCC1 (requisitos RF01–RF24, RNF01–RNF11) e o "Detalhamento das Sprints Futuras", alinhando as datas do "Histórico de Sprints Realizadas" com a "Tabela Sintética de Sprints" (fonte da verdade) e corrigindo um erro sistemático de inversão entre Sprint 4 e Sprint 5 identificado na Matriz de Rastreabilidade (RF10, RF13–16, RF23, RNF01–03, RNF06, RNF11) e na Matriz de Riscos (R01, R04). O detalhamento da Sprint 4 foi reescrito para refletir o trabalho real executado (escadas, pulo, `feature/reset-queda`), com status "Em Andamento". *Revisão ainda pendente de validação final pelos autores.*
- **GitHub/PRs:** fluxo de branch-per-feature consolidado, com diversas PRs já mergeadas (entre outras, #15 `fix/barril`, #16 `feature/add-elevador-descendo`, #17 `feature/add-elevador-subindo`, #18 `feat/foguinho`), todas seguindo o formato padronizado de descrição.

### 5.5 Áudio (iniciado)

Trabalho de trilha sonora e efeitos sonoros iniciado em novembro/2026, com direção estética definida: trilha e efeitos sonoros alinhados à estética Steamboat Willie / rubber hose dos anos 1920, usando exclusivamente material livre de direitos autorais. Implementação ainda não iniciada no projeto Unity — este item permanece como trabalho em andamento para os próximos ciclos.

---

## 6. Estudo Piloto de Avaliação

Ainda não iniciado. Depende da conclusão da integração completa hardware↔software (camada de Comunicação já implementada e validada em bancada, conforme 5.1; integração ponta-a-ponta com o jogo completo ainda pendente) e da finalização dos itens remanescentes listados na seção 7.

---

## 7. Conclusão e Trabalhos Futuros

**Itens em aberto / pendências consolidadas:**

1. Ampliação artística do desenho de cada sprite dentro do espaço extra de padding criado em `dk_sprites.png` (trabalho manual).
2. Confirmação em teste no Editor de que os bugs de pulo (duplo aperto / pulo na ponta da escada) estão de fato resolvidos na prática.
3. Validação final, pelos autores, das correções feitas no cronograma do Notion (Sprint 4/5, matrizes de rastreabilidade e de risco).
4. Decidir se `pr-description-reset-queda.md` deve ser salvo na pasta de documentação do projeto, junto aos demais `pr-description-*.md`.
5. Integração ponta-a-ponta entre a camada de Comunicação (já implementada: `IBallCommunication`/`SerialBallCommunication`/`MockBallCommunication`/`BallReleaseBridge`) e o restante do jogo rodando em conjunto com o hardware físico montado (branch `feature/comunicacao-serial` ainda não integrada a `develop`).
6. Fonte de alimentação externa dedicada para o servo motor (evitar sobrecarga da alimentação via USB/Arduino).
7. Isolamento físico mais robusto entre os dois pares de sensores infravermelhos, para reduzir ainda mais a interferência cruzada.
8. Calibração mais robusta do tempo de trânsito de uma esfera única pelo sensor (`duracaoTransitoUmaEsfera`).
9. Confirmação de que os drivers do Arduino foram reinstalados com sucesso em todas as máquinas usadas (porta COM reconhecida de forma consistente).
10. Substituição dos sprites temporários do Donkey Kong original pelos sprites oficiais do jogo, quando disponibilizados pelo orientador (arquitetura de nomes/IDs já preparada para troca com mínimo esforço).
11. Implementação efetiva da trilha sonora e efeitos sonoros (estética Steamboat Willie / rubber hose, material livre de direitos autorais) no projeto Unity.
12. Realização do Estudo Piloto de Avaliação (seção 6), após conclusão dos itens acima.
13. Revisão final dos Objetivos (1.3) e atualização geral da Introdução (1.5), a serem feitas por último, depois de consolidado todo o restante do corpo do TCC2.
14. Revisão do Referencial Teórico (seção 2) à luz da experiência prática obtida no bring-up de hardware e no desenvolvimento de software, se o orientador considerar relevante.

---

*Documento consolidado a partir de dois registros de desenvolvimento complementares: um focado na camada de Comunicação/hardware (Arduino, sensores, servo, protocolo serial) e outro focado em Lógica de Jogo, Apresentação, produção de assets e gerenciamento de projeto. Ambos cobrem o mesmo período de trabalho prático do TCC2.*
