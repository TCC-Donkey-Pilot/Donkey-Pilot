using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: renderiza o HUD diretamente na grade nativa Pixel Perfect (256x192,
// 16 PPU) usando um SpriteRenderer com textura Point-filtered.
// - Canto superior direito: ícones pixel-art das vidas (estilo arcade clássico / referência).
// - Centro da tela (apenas em Vitória ou Game Over): caixa arcade proporcional à resolução 256x192.
public class GameHUD : MonoBehaviour
{
    private const int ScreenWidth = 256;
    private const int ScreenHeight = 192;
    private const float PixelsPerUnit = 16f;

    [Header("Exibição do HUD")]
    public bool showLivesHUD = true;

    [Header("Posição das Vidas (em pixels na grade 256x192, canto superior direito)")]
    public int livesRightMargin = 8;
    public int livesTopY = 162;

    private int displayedLives = -1;
    private bool isInfiniteMode = true;
    private GameState displayedState = GameState.Playing;
    private bool isDirty = true;

    private Texture2D hudTexture;
    private Color32[] pixelBuffer;
    private SpriteRenderer hudRenderer;

    private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
    private static readonly Color32 Black = new Color32(18, 18, 18, 255);
    private static readonly Color32 DarkGray = new Color32(58, 58, 58, 255);
    private static readonly Color32 MidGray = new Color32(140, 140, 140, 255);
    private static readonly Color32 White = new Color32(245, 245, 245, 255);

    // Ícone 11x10 das vidas no canto superior direito (estilo Steamboat / Arcade da imagem de referência:
    // "." = transparente, "B" = contorno/orelhas pretas, "W" = rosto/quepe branco, "G" = detalhe cinza)
    private static readonly string[] LifeIconRows =
    {
        "....WWW....", // topo do quepe
        "...WWWWW...", // quepe de capitão
        ".BBGGGGGBB.", // orelhas + aba do quepe
        "BBBBBBBBBBB", // orelhas + cabeça
        "BBBWWWWWBBB", // orelhas + testa branca
        ".BBWBBBWBB.", // olhos clássicos
        "..BWBBBWBB.", // olhos + focinho
        "..BWWWWWB..", // bochechas brancas
        "...BWWWB...", // queixo
        "....BBB...."  // base
    };

    // Fonte bitmap arcade 5x7 (cada caractere tem 5 colunas x 7 linhas)
    private static readonly Dictionary<char, string[]> Font5x7 = new Dictionary<char, string[]>
    {
        ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
        ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
        ['C'] = new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" },
        ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
        ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
        ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
        ['G'] = new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".####" },
        ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
        ['I'] = new[] { ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." },
        ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.." },
        ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
        ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
        ['M'] = new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" },
        ['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" },
        ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
        ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
        ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
        ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
        ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
        ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." },
        ['W'] = new[] { "#...#", "#...#", "#...#", "#...#", "#.#.#", "##.##", "#...#" },
        ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
        ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
        ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
        ['0'] = new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." },
        ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
        ['2'] = new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" },
        ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
        ['4'] = new[] { "#..#.", "#..#.", "#..#.", "#####", "...#.", "...#.", "...#." },
        ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
        ['6'] = new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." },
        ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
        ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
        ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." },
        ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
        [':'] = new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", "....." },
        ['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." },
        ['['] = new[] { ".###.", ".#...", ".#...", ".#...", ".#...", ".#...", ".###." },
        [']'] = new[] { ".###.", "...#.", "...#.", "...#.", "...#.", "...#.", ".###." },
        [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." }
    };

    private void Awake()
    {
        EnsureCanvasSprite();
    }

    private void OnEnable()
    {
        EnsureCanvasSprite();
        BindGameManager();
        isDirty = true;
    }

    private void Start()
    {
        BindGameManager();
        isDirty = true;
    }

    private void OnDisable()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnLivesChanged -= HandleLivesChanged;
            GameManager.Instance.OnGameOver -= HandleGameOver;
            GameManager.Instance.OnVictory -= HandleVictory;
            GameManager.Instance.OnGameRestarted -= HandleGameRestarted;
        }
    }

    private void LateUpdate()
    {
        if (hudRenderer != null && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            hudRenderer.transform.position = new Vector3(camPos.x, camPos.y, 0f);
        }

        if (GameManager.Instance != null)
        {
            if (displayedLives != GameManager.Instance.CurrentLives ||
                isInfiniteMode != GameManager.Instance.infiniteLives ||
                displayedState != GameManager.Instance.State)
            {
                displayedLives = GameManager.Instance.CurrentLives;
                isInfiniteMode = GameManager.Instance.infiniteLives;
                displayedState = GameManager.Instance.State;
                isDirty = true;
            }
        }

        if (isDirty)
        {
            RedrawHUD();
            isDirty = false;
        }
    }

    private void EnsureCanvasSprite()
    {
        if (hudTexture == null)
        {
            hudTexture = new Texture2D(ScreenWidth, ScreenHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            pixelBuffer = new Color32[ScreenWidth * ScreenHeight];
        }

        if (hudRenderer == null)
        {
            Transform existingChild = transform.Find("PixelPerfectHUDLayer");
            GameObject layerGo = existingChild != null ? existingChild.gameObject : new GameObject("PixelPerfectHUDLayer");
            layerGo.transform.SetParent(transform, false);
            layerGo.transform.position = Vector3.zero;

            hudRenderer = layerGo.GetComponent<SpriteRenderer>();
            if (hudRenderer == null)
            {
                hudRenderer = layerGo.AddComponent<SpriteRenderer>();
            }

            hudRenderer.sortingOrder = 200;
            hudRenderer.sprite = Sprite.Create(
                hudTexture,
                new Rect(0, 0, ScreenWidth, ScreenHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit
            );
        }
    }

    private void BindGameManager()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        GameManager.Instance.OnLivesChanged -= HandleLivesChanged;
        GameManager.Instance.OnGameOver -= HandleGameOver;
        GameManager.Instance.OnVictory -= HandleVictory;
        GameManager.Instance.OnGameRestarted -= HandleGameRestarted;

        GameManager.Instance.OnLivesChanged += HandleLivesChanged;
        GameManager.Instance.OnGameOver += HandleGameOver;
        GameManager.Instance.OnVictory += HandleVictory;
        GameManager.Instance.OnGameRestarted += HandleGameRestarted;

        displayedLives = GameManager.Instance.CurrentLives;
        isInfiniteMode = GameManager.Instance.infiniteLives;
        displayedState = GameManager.Instance.State;
        isDirty = true;
    }

    private void HandleLivesChanged(int currentLives, bool infinite)
    {
        displayedLives = currentLives;
        isInfiniteMode = infinite;
        isDirty = true;
    }

    private void HandleGameOver()
    {
        displayedState = GameState.GameOver;
        isDirty = true;
    }

    private void HandleVictory()
    {
        displayedState = GameState.Victory;
        isDirty = true;
    }

    private void HandleGameRestarted()
    {
        displayedState = GameState.Playing;
        isDirty = true;
    }

    private void RedrawHUD()
    {
        EnsureCanvasSprite();

        // Limpa todo o buffer com transparente
        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = Transparent;
        }

        // 1. Desenha as vidas no canto superior direito (como na imagem de referência)
        if (showLivesHUD)
        {
            DrawTopRightLives();
        }

        // 2. Desenha o card central estilo arcade se a partida terminou (Vitória ou Game Over)
        if (displayedState == GameState.Victory || displayedState == GameState.GameOver)
        {
            DrawEndGameArcadeBox();
        }

        hudTexture.SetPixels32(pixelBuffer);
        hudTexture.Apply(false);
    }

    private void DrawTopRightLives()
    {
        int iconWidth = 11;
        int iconSpacing = 13;
        int countToDraw = isInfiniteMode ? 3 : Mathf.Clamp(displayedLives, 0, 5);

        int rightmostX = ScreenWidth - livesRightMargin - iconWidth;

        for (int i = 0; i < countToDraw; i++)
        {
            int iconX = rightmostX - (countToDraw - 1 - i) * iconSpacing;
            DrawLifeIcon(iconX, livesTopY);
        }

        // Se estiver em modo de teste (vidas infinitas), exibe uma tag discreta "TESTE" acima dos ícones
        if (isInfiniteMode)
        {
            string badge = "TESTE";
            int textW = MeasureTextWidth(badge);
            int badgeX = ScreenWidth - livesRightMargin - textW;
            int badgeY = livesTopY + 13;
            DrawRect(badgeX - 2, badgeY - 1, textW + 4, 9, Black);
            DrawText(badge, badgeX, badgeY, MidGray);
        }
    }

    private void DrawEndGameArcadeBox()
    {
        // Caixa proporcional à tela de 256x192 (164x52 pixels, centralizada)
        int boxW = 164;
        int boxH = 52;
        int boxX = (ScreenWidth - boxW) / 2;
        int boxY = (ScreenHeight - boxH) / 2;

        // Sombra externa preta + moldura dupla estilo arcade anos 80 / cinema mudo
        DrawRect(boxX - 2, boxY - 2, boxW + 4, boxH + 4, Black);
        DrawBorder(boxX, boxY, boxW, boxH, White);
        DrawRect(boxX + 1, boxY + 1, boxW - 2, boxH - 2, Black);
        DrawBorder(boxX + 3, boxY + 3, boxW - 6, boxH - 6, DarkGray);

        string line1 = displayedState == GameState.Victory
            ? "VITORIA JOGADOR 1!"
            : "FIM DE JOGO";

        string line2 = displayedState == GameState.Victory
            ? "OBJETIVO ALCANCADO"
            : "VITORIA DO PETE!";

        string line3 = "[R] REINICIAR";

        DrawCenteredTextWithShadow(line1, boxY + 36, White, DarkGray);
        DrawCenteredText(line2, boxY + 22, MidGray);
        DrawCenteredText(line3, boxY + 9, White);
    }

    private void DrawLifeIcon(int startX, int startY)
    {
        int rows = LifeIconRows.Length;
        for (int r = 0; r < rows; r++)
        {
            string row = LifeIconRows[r];
            int py = startY + (rows - 1 - r);
            for (int c = 0; c < row.Length; c++)
            {
                char ch = row[c];
                if (ch == '.')
                {
                    continue;
                }

                Color32 color = ch == 'W' ? White : (ch == 'G' ? MidGray : Black);
                SetPixelSafe(startX + c, py, color);
            }
        }
    }

    private void DrawCenteredTextWithShadow(string text, int y, Color32 mainColor, Color32 shadowColor)
    {
        int width = MeasureTextWidth(text);
        int x = (ScreenWidth - width) / 2;
        DrawText(text, x + 1, y - 1, shadowColor);
        DrawText(text, x, y, mainColor);
    }

    private void DrawCenteredText(string text, int y, Color32 color)
    {
        int width = MeasureTextWidth(text);
        int x = (ScreenWidth - width) / 2;
        DrawText(text, x, y, color);
    }

    private int MeasureTextWidth(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }
        return text.Length * 6 - 1;
    }

    private void DrawText(string text, int startX, int startY, Color32 color)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        string upper = text.ToUpperInvariant();
        int cursorX = startX;

        for (int i = 0; i < upper.Length; i++)
        {
            char ch = upper[i];
            if (Font5x7.TryGetValue(ch, out string[] glyph))
            {
                for (int r = 0; r < 7; r++)
                {
                    string row = glyph[r];
                    int py = startY + (6 - r);
                    for (int c = 0; c < 5; c++)
                    {
                        if (row[c] == '#')
                        {
                            SetPixelSafe(cursorX + c, py, color);
                        }
                    }
                }
            }
            cursorX += 6;
        }
    }

    private void DrawRect(int x, int y, int w, int h, Color32 color)
    {
        for (int py = y; py < y + h; py++)
        {
            for (int px = x; px < x + w; px++)
            {
                SetPixelSafe(px, py, color);
            }
        }
    }

    private void DrawBorder(int x, int y, int w, int h, Color32 color)
    {
        for (int px = x; px < x + w; px++)
        {
            SetPixelSafe(px, y, color);
            SetPixelSafe(px, y + h - 1, color);
        }

        for (int py = y; py < y + h; py++)
        {
            SetPixelSafe(x, py, color);
            SetPixelSafe(x + w - 1, py, color);
        }
    }

    private void SetPixelSafe(int x, int y, Color32 color)
    {
        if (x >= 0 && x < ScreenWidth && y >= 0 && y < ScreenHeight)
        {
            pixelBuffer[y * ScreenWidth + x] = color;
        }
    }
}
