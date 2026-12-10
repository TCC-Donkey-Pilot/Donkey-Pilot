using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: renderiza a tela de instruções/tutorial (RF05 / RNF09) diretamente
// na grade nativa Pixel Perfect 4:5 (256x320, 16 PPU) na mesma estética monocromática
// Steamboat Willie da TitleScene, detalhando os controles do Jogador 1 (digital) e do
// Jogador 2 (interface tangível).
[ExecuteAlways]
public class InstructionsScreenView : MonoBehaviour
{
    public const int ScreenWidth = 256;
    public const int ScreenHeight = 320;
    public const float PixelsPerUnit = 16f;

    [Header("Botões (Pixel X: 0..256, Y: 0..320)")]
    public RectInt backButtonRect = new RectInt(24, 40, 96, 24);
    public RectInt playButtonRect = new RectInt(136, 40, 96, 24);

    [Header("Estética de Filme Antigo (Steamboat Willie)")]
    public bool enableVintageFilmEffect = true;
    [Range(4f, 24f)]
    public float filmAnimationFps = 12f;

    private Texture2D screenTexture;
    private Color32[] pixelBuffer;
    private SpriteRenderer screenRenderer;

    private int selectedOptionIndex = InstructionsScreenController.OptionPlay; // JOGAR selecionado por padrão
    private int hoveredOptionIndex = -1;
    private bool isDirty = true;
    private float animTimer;
    private int animFrame;

    private static readonly Color32 Black = new Color32(18, 18, 18, 255);
    private static readonly Color32 DeepGray = new Color32(34, 34, 34, 255);
    private static readonly Color32 DarkGray = new Color32(68, 68, 68, 255);
    private static readonly Color32 MidGray = new Color32(138, 138, 138, 255);
    private static readonly Color32 LightGray = new Color32(198, 198, 198, 255);
    private static readonly Color32 White = new Color32(245, 245, 245, 255);

    // Ícone 16x16: Arcade Stick + Botão de Pulo (desenhado em escala 2x = 32x32)
    private static readonly string[] ArcadeStickIcon =
    {
        "....BBBB........",
        "...BWWWWB.......",
        "...BWWWWB.......",
        "...BWWMWB.......",
        "....BBBB........",
        ".....BM.........",
        ".....BM.........",
        ".....BM....BBB..",
        ".....BM...BWWWB.",
        "..BBBBBBBBBBBBBB",
        ".BMMMMMMMMMMMMMB",
        ".BDDDDDDDDDDDDDB",
        ".BDDDDDDDDDDDDDB",
        ".BDDDDDDDDDDDDDB",
        "..BBBBBBBBBBBBBB",
        "................"
    };

    // Ícone 16x16: Chaminé do barco (esfera animada é desenhada acima dela)
    private static readonly string[] ChimneyIcon =
    {
        "................",
        "................",
        "................",
        "................",
        "................",
        "....BBBBBBBB....",
        "...BWWWWWWWWB...",
        "...BWWWWWWWWB...",
        "....BBBBBBBB....",
        "....BMMMMMMB....",
        "....BMMMMMMB....",
        "....BMMMMMMB....",
        "..BBBBBBBBBBBB..",
        ".BDDDDDDDDDDDDB.",
        ".BBBBBBBBBBBBBB.",
        "................"
    };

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
        ['>'] = new[] { "#....", ".#...", "..#..", "...#.", "..#..", ".#...", "#...." },
        ['<'] = new[] { "....#", "...#.", "..#..", ".#...", "..#..", "...#.", "....#" },
        ['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." },
        ['='] = new[] { ".....", ".....", "#####", ".....", "#####", ".....", "....." },
        ['+'] = new[] { ".....", "..#..", "..#..", "#####", "..#..", "..#..", "....." },
        ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
        [':'] = new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", "....." },
        ['/'] = new[] { "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#...." },
        ['('] = new[] { "...#.", "..#..", ".#...", ".#...", ".#...", "..#..", "...#." },
        [')'] = new[] { ".#...", "..#..", "...#.", "...#.", "...#.", "..#..", ".#..." },
        [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." }
    };

    private void Awake()
    {
        EnsureCanvasSprite();
    }

    private void OnEnable()
    {
        EnsureCanvasSprite();
        isDirty = true;
    }

    private void OnValidate()
    {
        isDirty = true;
    }

    private void Update()
    {
        if (Application.isPlaying)
        {
            float step = 1f / Mathf.Max(1f, filmAnimationFps);
            animTimer += Time.deltaTime;
            if (animTimer >= step)
            {
                animTimer -= step;
                animFrame++;
                isDirty = true;
            }
        }
    }

    private void LateUpdate()
    {
        if (screenRenderer != null && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            screenRenderer.transform.position = new Vector3(camPos.x, camPos.y, 0f);
        }

        if (isDirty)
        {
            Redraw();
            isDirty = false;
        }
    }

    public void SetSelectionState(int selectedIndex, int hoveredIndex)
    {
        if (selectedOptionIndex != selectedIndex || hoveredOptionIndex != hoveredIndex)
        {
            selectedOptionIndex = selectedIndex;
            hoveredOptionIndex = hoveredIndex;
            isDirty = true;
        }
    }

    public int GetOptionAtWorldPoint(Vector3 worldPoint)
    {
        Vector3 camPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        float px = (worldPoint.x - camPos.x) * PixelsPerUnit + ScreenWidth / 2f;
        float py = (worldPoint.y - camPos.y) * PixelsPerUnit + ScreenHeight / 2f;
        Vector2Int pixel = new Vector2Int(Mathf.FloorToInt(px), Mathf.FloorToInt(py));

        if (backButtonRect.Contains(pixel))
        {
            return InstructionsScreenController.OptionBack;
        }
        if (playButtonRect.Contains(pixel))
        {
            return InstructionsScreenController.OptionPlay;
        }
        return -1;
    }

    public void Redraw()
    {
        EnsureCanvasSprite();

        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = Black;
        }

        DrawCinemaFrame();
        DrawHeader();
        DrawPlayer1Card();
        DrawPlayer2Card();
        DrawActionButtons();
        DrawFooterHint();

        if (enableVintageFilmEffect && Application.isPlaying)
        {
            DrawVintageFilmOverlay();
        }

        screenTexture.SetPixels32(pixelBuffer);
        screenTexture.Apply(false);
    }

    private void EnsureCanvasSprite()
    {
        bool needsNewTexture = screenTexture == null || screenTexture.width != ScreenWidth || screenTexture.height != ScreenHeight;
        if (needsNewTexture)
        {
            screenTexture = new Texture2D(ScreenWidth, ScreenHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            pixelBuffer = new Color32[ScreenWidth * ScreenHeight];
        }

        if (screenRenderer == null)
        {
            Transform existing = transform.Find("PixelPerfectInstructionsLayer");
            GameObject layerGo = existing != null ? existing.gameObject : new GameObject("PixelPerfectInstructionsLayer");
            layerGo.transform.SetParent(transform, false);
            layerGo.transform.position = Vector3.zero;

            screenRenderer = layerGo.GetComponent<SpriteRenderer>();
            if (screenRenderer == null)
            {
                screenRenderer = layerGo.AddComponent<SpriteRenderer>();
            }

            screenRenderer.sortingOrder = 100;
        }

        if (needsNewTexture || screenRenderer.sprite == null ||
            Mathf.RoundToInt(screenRenderer.sprite.rect.width) != ScreenWidth ||
            Mathf.RoundToInt(screenRenderer.sprite.rect.height) != ScreenHeight)
        {
            screenRenderer.sprite = Sprite.Create(
                screenTexture,
                new Rect(0, 0, ScreenWidth, ScreenHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit
            );
        }
    }

    private void DrawCinemaFrame()
    {
        DrawRect(12, 12, ScreenWidth - 24, ScreenHeight - 24, DeepGray);
        DrawRect(16, 16, ScreenWidth - 32, ScreenHeight - 32, Black);

        DrawBorder(6, 6, ScreenWidth - 12, ScreenHeight - 12, White);
        DrawBorder(9, 9, ScreenWidth - 18, ScreenHeight - 18, DarkGray);
        DrawBorder(11, 11, ScreenWidth - 22, ScreenHeight - 22, MidGray);
    }

    private void DrawHeader()
    {
        DrawCenteredTextWithShadow("TUTORIAL", 286, White, DarkGray, 2, 1);
        DrawRect(24, 278, ScreenWidth - 48, 1, MidGray);
    }

    private void DrawPlayer1Card()
    {
        int x = 18;
        int y = 178;
        int w = 220;
        int h = 92;

        DrawRect(x, y, w, h, DeepGray);
        DrawBorder(x, y, w, h, LightGray);

        // Faixa de título
        DrawRect(x + 1, y + h - 15, w - 2, 14, DarkGray);
        DrawCenteredText("J1: TICO (DIGITAL)", y + h - 11, White, 1);

        // Ícone do arcade stick
        DrawPixelIcon(ArcadeStickIcon, x + 8, y + 26, 2);

        // Instruções diretas (leitura única - RNF09)
        int textX = x + 48;
        DrawText("STICK: ANDAR E SUBIR", textX, y + 58, White, 1);
        DrawText("BOTAO: PULAR OBSTACULOS", textX, y + 44, White, 1);
        DrawText("3 VIDAS POR PARTIDA", textX, y + 28, MidGray, 1);

        DrawRect(x + 6, y + 18, w - 12, 1, DarkGray);
        DrawCenteredText("META: CHEGAR NA CABINE!", y + 6, LightGray, 1);
    }

    private void DrawPlayer2Card()
    {
        int x = 18;
        int y = 78;
        int w = 220;
        int h = 92;

        DrawRect(x, y, w, h, DeepGray);
        DrawBorder(x, y, w, h, LightGray);

        // Faixa de título
        DrawRect(x + 1, y + h - 15, w - 2, 14, DarkGray);
        DrawCenteredText("J2: CANO (TANGIVEL)", y + h - 11, White, 1);

        // Ícone da chaminé + esfera física caindo
        int iconX = x + 8;
        int iconY = y + 26;
        DrawPixelIcon(ChimneyIcon, iconX, iconY, 2);

        // Esfera animada descendo em direção à boca da chaminé
        int dropOffset = Application.isPlaying ? (animFrame / 2) % 8 : 2;
        int ballCenterX = iconX + 16;
        int ballCenterY = iconY + 30 - dropOffset;
        DrawFilledCircle(ballCenterX, ballCenterY, 3, White);
        SetPixelSafe(ballCenterX - 1, ballCenterY + 1, LightGray);

        // Instruções diretas (leitura única - RNF09)
        int textX = x + 48;
        DrawText("SOLTE ESFERAS NA CHAMINE", textX, y + 58, White, 1);
        DrawText("ESFERA = BARRIL NO JOGO", textX, y + 44, White, 1);
        DrawText("1A ESFERA INICIA O JOGO", textX, y + 28, MidGray, 1);

        DrawRect(x + 6, y + 18, w - 12, 1, DarkGray);
        DrawCenteredText("META: IMPEDIR A SUBIDA!", y + 6, LightGray, 1);
    }

    private void DrawActionButtons()
    {
        DrawButton(
            backButtonRect,
            "VOLTAR",
            isSelected: selectedOptionIndex == InstructionsScreenController.OptionBack,
            isHovered: hoveredOptionIndex == InstructionsScreenController.OptionBack
        );

        DrawButton(
            playButtonRect,
            "JOGAR",
            isSelected: selectedOptionIndex == InstructionsScreenController.OptionPlay,
            isHovered: hoveredOptionIndex == InstructionsScreenController.OptionPlay
        );
    }

    private void DrawButton(RectInt rect, string text, bool isSelected, bool isHovered)
    {
        int x = rect.x;
        int y = rect.y;
        int w = rect.width;
        int h = rect.height;

        bool highlighted = isHovered || isSelected;
        Color32 fillColor = isHovered ? White : (isSelected ? DeepGray : Black);
        Color32 borderColor = highlighted ? White : DarkGray;
        Color32 innerBorder = isHovered ? DarkGray : (isSelected ? MidGray : DeepGray);
        Color32 textColor = isHovered ? Black : (isSelected ? White : LightGray);

        DrawRect(x + 2, y - 2, w, h, DarkGray);
        DrawRect(x, y, w, h, fillColor);
        DrawBorder(x, y, w, h, borderColor);
        DrawBorder(x + 2, y + 2, w - 4, h - 4, innerBorder);

        bool showArrows = isSelected && (!Application.isPlaying || (animFrame / 5) % 2 == 0 || isHovered);
        string label = showArrows ? $"> {text} <" : $"  {text}  ";
        int textW = MeasureTextWidth(label, 1);
        int tx = x + (w - textW) / 2;
        int ty = y + (h - 7) / 2;

        if (!isHovered)
        {
            DrawText(label, tx + 1, ty - 1, Black, 1);
        }
        DrawText(label, tx, ty, textColor, 1);
    }

    private void DrawFooterHint()
    {
        DrawCenteredText("ESQ/DIR OU CLIQUE + PULO", 20, MidGray, 1);
    }

    private void DrawPixelIcon(string[] rows, int startX, int startY, int scale)
    {
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            int py = startY + (rows.Length - 1 - r) * scale;
            for (int c = 0; c < row.Length; c++)
            {
                char ch = row[c];
                if (ch == '.')
                {
                    continue;
                }

                Color32 color = ch switch
                {
                    'W' => White,
                    'M' => MidGray,
                    'D' => DarkGray,
                    _ => Black
                };
                DrawRect(startX + c * scale, py, scale, scale, color);
            }
        }
    }

    private void DrawFilledCircle(int cx, int cy, int radius, Color32 color)
    {
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (dx * dx + dy * dy <= radius * radius)
                {
                    SetPixelSafe(cx + dx, cy + dy, color);
                }
            }
        }
    }

    private void DrawVintageFilmOverlay()
    {
        int seed = animFrame * 7919 + 211;
        if (seed % 3 == 0)
        {
            int scratchX = 16 + Mathf.Abs((seed * 31) % (ScreenWidth - 32));
            for (int y = 14; y < ScreenHeight - 14; y += 2)
            {
                SetPixelSafe(scratchX, y, DarkGray);
            }
        }

        for (int i = 0; i < 18; i++)
        {
            int h = (seed + i * 265443576) & 0x7FFFFFFF;
            int gx = 12 + (h % (ScreenWidth - 24));
            int gy = 12 + ((h / 257) % (ScreenHeight - 24));
            SetPixelSafe(gx, gy, (i % 2 == 0) ? DarkGray : MidGray);
        }
    }

    private void DrawCenteredTextWithShadow(string text, int y, Color32 mainColor, Color32 shadowColor, int scale, int shadowOffset)
    {
        int width = MeasureTextWidth(text, scale);
        int x = (ScreenWidth - width) / 2;
        DrawText(text, x + shadowOffset, y - shadowOffset, shadowColor, scale);
        DrawText(text, x, y, mainColor, scale);
    }

    private void DrawCenteredText(string text, int y, Color32 color, int scale)
    {
        int width = MeasureTextWidth(text, scale);
        int x = (ScreenWidth - width) / 2;
        DrawText(text, x, y, color, scale);
    }

    private int MeasureTextWidth(string text, int scale)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }
        return (text.Length * 6 - 1) * scale;
    }

    private void DrawText(string text, int startX, int startY, Color32 color, int scale)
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
                    int py = startY + (6 - r) * scale;
                    for (int c = 0; c < 5; c++)
                    {
                        if (row[c] == '#')
                        {
                            DrawRect(cursorX + c * scale, py, scale, scale, color);
                        }
                    }
                }
            }
            cursorX += 6 * scale;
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
