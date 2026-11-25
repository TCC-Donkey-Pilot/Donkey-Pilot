using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: renderiza o HUD diretamente na grade nativa Pixel Perfect (256x320,
// 16 PPU) usando um SpriteRenderer com textura Point-filtered.
// Fiel à imagem de referência e ao arcade clássico de 1981:
// - Canto superior direito:
//   1. Box do BONUS (moldura retangular com "BONUS" no topo e valor numérico embaixo)
//   2. Pontuação (SCORE de 4 dígitos)
//   3. Ícones pixel-art das vidas
// Todos os elementos possuem posições X e Y configuráveis individualmente e alças de arrastar
// (Handles) no Scene View da Unity para você posicionar livremente pelo editor!
[ExecuteAlways]
public class GameHUD : MonoBehaviour
{
    public const int ScreenWidth = 256;
    public const int ScreenHeight = 320;
    public const float PixelsPerUnit = 16f;

    [Header("Exibição do HUD")]
    public bool showHUD = true;

    [Header("Posição do Box BONUS (Pixel X: 0..256, Y: 0..320)")]
    public Vector2Int bonusBoxPos = new Vector2Int(138, 288);
    public Vector2Int bonusBoxSize = new Vector2Int(46, 20);

    [Header("Posição do SCORE (Pixel X: 0..256, Y: 0..320)")]
    public Vector2Int scorePos = new Vector2Int(192, 295);

    [Header("Posição das VIDAS (Pixel X: 0..256, Y: 0..320)")]
    public Vector2Int livesStartPos = new Vector2Int(237, 292);
    public int livesSpacing = 13;

    private int displayedLives = 3;
    private int displayedScore = 0;
    private int displayedBonus = 5000;
    private bool isInfiniteMode = true;
    private GameState displayedState = GameState.WaitingForFirstBarrel;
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
            GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
            GameManager.Instance.OnBonusChanged -= HandleBonusChanged;
            GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
            GameManager.Instance.OnGameOver -= HandleGameOver;
            GameManager.Instance.OnVictory -= HandleVictory;
            GameManager.Instance.OnGameRestarted -= HandleGameRestarted;
        }
    }

    private void OnValidate()
    {
        isDirty = true;
    }

    private void LateUpdate()
    {
        if (hudRenderer != null && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            hudRenderer.transform.position = new Vector3(camPos.x, camPos.y, 0f);
        }

        if (Application.isPlaying && GameManager.Instance != null)
        {
            if (displayedLives != GameManager.Instance.CurrentLives ||
                displayedScore != GameManager.Instance.Score ||
                displayedBonus != GameManager.Instance.BonusTimer ||
                isInfiniteMode != GameManager.Instance.infiniteLives ||
                displayedState != GameManager.Instance.State)
            {
                displayedLives = GameManager.Instance.CurrentLives;
                displayedScore = GameManager.Instance.Score;
                displayedBonus = GameManager.Instance.BonusTimer;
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
        bool needsNewTexture = hudTexture == null || hudTexture.width != ScreenWidth || hudTexture.height != ScreenHeight;
        if (needsNewTexture)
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
        }

        if (needsNewTexture || hudRenderer.sprite == null ||
            Mathf.RoundToInt(hudRenderer.sprite.rect.width) != ScreenWidth ||
            Mathf.RoundToInt(hudRenderer.sprite.rect.height) != ScreenHeight)
        {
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
        GameManager.Instance.OnScoreChanged -= HandleScoreChanged;
        GameManager.Instance.OnBonusChanged -= HandleBonusChanged;
        GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
        GameManager.Instance.OnGameOver -= HandleGameOver;
        GameManager.Instance.OnVictory -= HandleVictory;
        GameManager.Instance.OnGameRestarted -= HandleGameRestarted;

        GameManager.Instance.OnLivesChanged += HandleLivesChanged;
        GameManager.Instance.OnScoreChanged += HandleScoreChanged;
        GameManager.Instance.OnBonusChanged += HandleBonusChanged;
        GameManager.Instance.OnMatchStarted += HandleMatchStarted;
        GameManager.Instance.OnGameOver += HandleGameOver;
        GameManager.Instance.OnVictory += HandleVictory;
        GameManager.Instance.OnGameRestarted += HandleGameRestarted;

        displayedLives = GameManager.Instance.CurrentLives;
        displayedScore = GameManager.Instance.Score;
        displayedBonus = GameManager.Instance.BonusTimer;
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

    private void HandleScoreChanged(int newScore)
    {
        displayedScore = newScore;
        isDirty = true;
    }

    private void HandleBonusChanged(int newBonus)
    {
        displayedBonus = newBonus;
        isDirty = true;
    }

    private void HandleMatchStarted()
    {
        displayedState = GameState.Playing;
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
        displayedState = GameManager.Instance != null ? GameManager.Instance.State : GameState.WaitingForFirstBarrel;
        isDirty = true;
    }

    public void RedrawHUD()
    {
        EnsureCanvasSprite();

        // Limpa todo o buffer com transparente
        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = Transparent;
        }

        if (showHUD)
        {
            DrawTopHUD();
        }

        if (Application.isPlaying && displayedState == GameState.WaitingForFirstBarrel)
        {
            DrawWaitingStartArcadeBox();
        }
        else if (displayedState == GameState.Victory || displayedState == GameState.GameOver)
        {
            DrawEndGameArcadeBox();
        }

        hudTexture.SetPixels32(pixelBuffer);
        hudTexture.Apply(false);
    }

    private void DrawTopHUD()
    {
        // 1. Box do BONUS
        int boxW = bonusBoxSize.x;
        int boxH = bonusBoxSize.y;
        int boxX = bonusBoxPos.x;
        int boxY = bonusBoxPos.y;

        DrawRect(boxX, boxY, boxW, boxH, Black);
        DrawBorder(boxX, boxY, boxW, boxH, White);

        int bonusLabelW = MeasureTextWidth("BONUS");
        int bonusLabelX = boxX + (boxW - bonusLabelW) / 2;
        DrawText("BONUS", bonusLabelX, boxY + boxH - 9, White);

        DrawRect(boxX + 1, boxY + boxH - 11, boxW - 2, 1, DarkGray);

        string bonusValStr = displayedBonus.ToString();
        int bonusValW = MeasureTextWidth(bonusValStr);
        int bonusValX = boxX + (boxW - bonusValW) / 2;
        DrawText(bonusValStr, bonusValX, boxY + 2, White);

        // 2. SCORE (4 dígitos)
        string scoreStr = displayedScore.ToString("D4");
        DrawText(scoreStr, scorePos.x, scorePos.y, White);

        // 3. Vidas
        int countToDraw = isInfiniteMode ? 3 : Mathf.Clamp(displayedLives, 0, 5);
        for (int i = 0; i < countToDraw; i++)
        {
            int iconX = livesStartPos.x - (countToDraw - 1 - i) * livesSpacing;
            DrawLifeIcon(iconX, livesStartPos.y);
        }
    }

    private void DrawWaitingStartArcadeBox()
    {
        int boxW = 176;
        int boxH = 36;
        int boxX = (ScreenWidth - boxW) / 2;
        int boxY = (ScreenHeight - boxH) / 2;

        DrawRect(boxX - 2, boxY - 2, boxW + 4, boxH + 4, Black);
        DrawBorder(boxX, boxY, boxW, boxH, White);
        DrawRect(boxX + 1, boxY + 1, boxW - 2, boxH - 2, Black);
        DrawBorder(boxX + 3, boxY + 3, boxW - 6, boxH - 6, DarkGray);

        DrawCenteredTextWithShadow("AGUARDANDO INICIO", boxY + 20, White, DarkGray);
        DrawCenteredText("LANCE O PRIMEIRO BARRIL", boxY + 7, MidGray);
    }

    private void DrawEndGameArcadeBox()
    {
        int boxW = 168;
        int boxH = 58;
        int boxX = (ScreenWidth - boxW) / 2;
        int boxY = (ScreenHeight - boxH) / 2;

        DrawRect(boxX - 2, boxY - 2, boxW + 4, boxH + 4, Black);
        DrawBorder(boxX, boxY, boxW, boxH, White);
        DrawRect(boxX + 1, boxY + 1, boxW - 2, boxH - 2, Black);
        DrawBorder(boxX + 3, boxY + 3, boxW - 6, boxH - 6, DarkGray);

        string line1 = displayedState == GameState.Victory
            ? "VITORIA JOGADOR 1!"
            : "FIM DE JOGO";

        string line2 = displayedState == GameState.Victory
            ? $"SCORE FINAL: {displayedScore:D4}"
            : "VITORIA DO PETE!";

        string line3 = "[R] REINICIAR";

        DrawCenteredTextWithShadow(line1, boxY + 41, White, DarkGray);
        DrawCenteredText(line2, boxY + 25, displayedState == GameState.Victory ? White : MidGray);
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
