# Documentação Técnica do Projeto TCC - Donkey Kong Clone (Pixel Perfect)

Esta documentação detalha a arquitetura, física e lógica de programação implementadas para garantir que o jogo funcione em **Pixel Perfect** (sem distorção ou rotação de pixels nos sprites) e que a movimentação do Mario e dos barris ocorra de forma fluida.

---

## 1. Arquitetura Geral do Código (Runtime vs. Editor)

O projeto separa estritamente a **lógica do jogo** (que roda no console/build final) da **lógica do editor** (ferramentas visuais de auxílio no Unity). Esta divisão é obrigatória no Unity para evitar erros de build e manter o projeto organizado.

*   **Runtime (`Assets/Scripts/`)**: Contém scripts de jogo que herdam de `MonoBehaviour`. Eles gerenciam física, animações e lógica durante a gameplay. São compilados no arquivo `Assembly-CSharp.csproj`.
*   **Editor (`Assets/Scripts/Editor/`)**: Contém scripts que estendem as ferramentas do Unity e herdam de `Editor`. Eles gerenciam as alças (handles) no Scene View e ferramentas de menu. Não entram na build final do jogo e são compilados no `Assembly-CSharp-Editor.csproj`.

---

## 2. Plataformas Pixel-Perfect (`PlatformGrid.cs` e `PlatformGridEditor.cs`)

O Donkey Kong clássico possui vigas inclinadas. Em motores 2D modernos, inclinar um sprite rotacionando seu Transform gera serrilhado (aliasing) e faz os pixels rotacionarem diagonalmente, o que quebra a estética retrô.

### Como funciona a solução:
1.  **Pai Estático em Rotação, Filhos Retos**: O GameObject pai da plataforma pode ser livremente rotacionado (inclinado) na cena. Porém, em vez de renderizar o sprite no objeto pai, o script `PlatformGrid` gera GameObjects filhos (chamados `Girder_X`) para desenhar cada bloco de viga.
2.  **Reset de Rotação Global**: O script força a rotação global dos filhos para `Quaternion.identity` (rotação zero). Assim, mesmo que a plataforma pai esteja inclinada a 5 ou 10 graus, as vigas individuais continuam perfeitamente retas na tela.
3.  **Encaixe na Grade (Grid Snapping)**: As posições globais das vigas filhas são arredondadas para múltiplos de `1/16 = 0.0625` unidades (já que a densidade do sprite é de 16 Pixels Per Unit). Isso garante alinhamento pixel-perfect na tela.

### Colisão Lisa (Sem Enroscar):
*   Antigamente, usar vários colisores de caixas em escada fazia o Mario enroscar nos cantos de 1 pixel.
*   Agora, as plataformas usam um único **`EdgeCollider2D`** contínuo e liso que vai do início ao fim da rampa. O Mario e os barris deslizam suavemente.

### Colisão Unidirecional Nativa (Plataforma de Sentido Único):
*   Adicionamos o componente **`PlatformEffector2D`** nas plataformas.
*   Configuramos `surfaceArc = 150f`. Isso faz com que colisões de baixo para cima sejam ignoradas (Mario atravessa a plataforma ao pular) e colisões laterais (quando Mario bate na quina lateral da plataforma) também sejam ignoradas, permitindo que ele passe reto e só aterrisse se cair de cima para baixo.

### Editor Visual (`PlatformGridEditor.cs`):
*   Adiciona uma **alça verde** no Scene View na ponta da plataforma.
*   Arrastar horizontalmente altera o comprimento (`width`) da plataforma.
*   Arrastar verticalmente altera a **inclinação (rotação)** do transform da plataforma.
*   O atributo `[SelectionBase]` garante que ao clicar nas vigas na tela, você selecione o objeto pai facilitando mover ou deletar.

---

## 3. Escadas Pixel-Perfect (`LadderGrid.cs` e `LadderGridEditor.cs`)

Escadas esticadas via escala de transform distorcem a proporção dos pixels.

### Como funciona a solução:
1.  **Tiling (Repetição)**: O script `LadderGrid` altera o modo de desenho do `SpriteRenderer` para **Tiled** (repetição) e ajusta o tamanho vertical de acordo com a propriedade `height`.
2.  **Sincronização de Colisor**: O `BoxCollider2D` (gatilho de escalada) é redimensionado de forma idêntica à altura da imagem da escada.
3.  **Editor Visual (`LadderGridEditor.cs`)**:
    *   Desenha um **cone azul** no topo da escada no Scene View.
    *   Ao arrastá-lo, a escada cresce ou encolhe e o script reposiciona o GameObject para que a **base da escada continue fixa no chão**, expandindo apenas para cima.

---

## 4. Física do Mario (`Player.cs`)

Modificamos a detecção de chão para funcionar perfeitamente com rampas lisas e contínuas.

```csharp
// Trecho chave da detecção de chão em Player.cs
float bottomY = collider.bounds.min.y; // Ponto mais baixo do colisor do Mario
Vector2 originLeft = new Vector2(transform.position.x - halfWidth, bottomY + 0.05f);
Vector2 originRight = new Vector2(transform.position.x + halfWidth, bottomY + 0.05f);
```

*   **Ponto de Partida nos Pés**: Antes, o raio de detecção de chão começava no centro do Mario. Agora, calculamos `collider.bounds.min.y` para disparar os raios a partir dos **pés do Mario**, garantindo que ele detecte o chão inclinado mesmo a poucos milímetros de distância.
*   **Remoção de Código Redundante**: Retiramos a lógica manual de `Physics2D.IgnoreCollision` que causava travamentos, deixando o controle de plataformas de sentido único a cargo do `PlatformEffector2D` nativo do Unity.

---

## 5. Física dos Barris (`Barrel.cs`)

O rolamento dos barris ladeira abaixo foi otimizado para evitar aceleração excessiva e trepidações.

### Otimizações Implementadas:
1.  **Detecção de Direção Estática**:
    Ao colidir com o chão, o barril verifica se o objeto tem o script `PlatformGrid`. 
    *   Ele analisa o vetor de direção da rampa (`transform.right`) e checa se a rampa desce para a esquerda ou direita analisando o sinal de `transform.right.y`.
    *   Isso impede que o barril dependa da física instável do ponto de contato inicial, eliminando o bug de "rolar para o lado errado por um frame".
2.  **Velocidade Direta (Sem runaway speed)**:
    Em vez de aplicar forças de impulso acumulativas (`AddForce`) que faziam o barril disparar a velocidades absurdas ao quicar, definimos a velocidade do corpo rígido diretamente:
    ```csharp
    rigidbody.velocity = rollDirection * moveSpeed;
    ```
    Isso força o barril a manter uma velocidade constante e fiel ao fliperama clássico.

---

## 6. Ferramentas de Conversão de Nível (`PlatformConverter.cs`)

Para poupar trabalho manual de reconstrução da cena, este conversor lê objetos existentes na cena e faz a migração automática.

### Funcionalidades:
1.  **Menu "Convert Scene to Pixel Perfect"**:
    Varre a cena ativa procurando plataformas (Layer 6) e escadas (Layer 7). Ele calcula os pontos inicial e final originais com base em seus Transforms antigos esticados/rotacionados, substitui pelos componentes `PlatformGrid` e `LadderGrid` e reconstrói as posições perfeitamente.
2.  **Menu "Merge Adjacent Platforms"**:
    Se você montou rampas usando várias plaquetas pequenas lado a lado com 1 pixel de desnível, esta ferramenta identifica os blocos adjacentes horizontais na mesma rampa, une-os em um único GameObject de plataforma contínuo e gera um colisor de rampa liso, deletando os objetos duplicados e limpando a cena.

---

## Dicas de Desenvolvimento para a Equipe de TCC
*   **Não use a ferramenta "Scale" ou "Rotate" padrão nas escadas**. Ajuste o tamanho usando a alça azul ciano no topo da escada no Scene View.
*   **Use a ferramenta de movimentação e rotação livre nas plataformas**. A largura (`width`) deve ser ajustada apenas pela seta vermelha da ponta verde no Scene View.
*   Qualquer novo Prefab de viga ou escada trazido para a cena pode ser convertido selecionando a opção **Tools > Donkey Kong > Convert Scene to Pixel Perfect** no menu superior do Unity.
