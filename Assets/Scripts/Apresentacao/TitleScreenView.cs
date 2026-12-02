using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: renderiza a tela de título (RF03) diretamente na grade nativa
// Pixel Perfect 4:5 (256x320, 16 PPU) na estética monocromática inspirada em Steamboat Willie
// (1928), com título DONKEY PILOT, botão JOGAR interativo e efeito sutil de filme antigo.
[ExecuteAlways]
public class TitleScreenView : MonoBehaviour
{
    public const int ScreenWidth = 256;
    public const int ScreenHeight = 320;
    public const float PixelsPerUnit = 16f;

    [Header("Arte de Fundo Opcional (Aseprite)")]
    [Tooltip("Se preenchido, exibe este sprite por baixo da interface da tela de título")]
    public Sprite customBackgroundSprite;

    [Header("Botões do Menu (Pixel X: 0..256, Y: 0..320)")]
    public RectInt playButtonRect = new RectInt(66, 98, 124, 22);
    public RectInt tutorialButtonRect = new RectInt(66, 72, 124, 18);
    public RectInt exitButtonRect = new RectInt(66, 48, 124, 18);

    [Header("Modal de Confirmação de Saída")]
    public RectInt confirmNoButtonRect = new RectInt(44, 122, 78, 22);
    public RectInt confirmYesButtonRect = new RectInt(134, 122, 78, 22);

    [Header("Estética de Filme Antigo (Steamboat Willie)")]
    public bool enableVintageFilmEffect = true;
    [Range(4f, 24f)]
    public float filmAnimationFps = 12f;

    private Texture2D screenTexture;
    private Color32[] pixelBuffer;
    private SpriteRenderer titleRenderer;
    private SpriteRenderer customBgRenderer;

    private int selectedOptionIndex = 0; // 0 = JOGAR, 1 = TUTORIAL, 2 = SAIR
    private int hoveredOptionIndex = -1;
    private bool showingExitConfirmation;
    private int confirmSelectedIndex = 0; // 0 = NAO, 1 = SIM
    private int confirmHoveredIndex = -1;
    private bool isDirty = true;
    private float animTimer;
    private int animFrame;

    private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
    private static readonly Color32 Black = new Color32(18, 18, 18, 255);
    private static readonly Color32 DeepGray = new Color32(34, 34, 34, 255);
    private static readonly Color32 DarkGray = new Color32(68, 68, 68, 255);
    private static readonly Color32 MidGray = new Color32(138, 138, 138, 255);
    private static readonly Color32 LightGray = new Color32(198, 198, 198, 255);
    private static readonly Color32 White = new Color32(245, 245, 245, 255);

    // Silhueta pixel-art retrô de um barco a vapor com duas chaminés (38x18 px, escala 2x = 76x36)
    // '.' = transparente, 'B' = preto, 'D' = cinza escuro, 'M' = cinza médio, 'W' = branco
    private static readonly string[] SteamboatRows =
    {
        "...................BBBB...............",
        "............BBBB...BWWB...............",
        "............BWWB...BBBB...............",
        "............BBBB...BMMB...............",
        "............BMMB...BMMB...............",
        "............BMMB...BMMB...............",
        ".......BBBBBBBBBBBBBBBBBBB............",
        ".......BWWWWWWWWWWWWWWWWWB............",
        ".......BWBBWBBWBBWBBWBBWWB............",
        ".......BWWWWWWWWWWWWWWWWWB............",
        "...BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB....",
        "..BWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWB...",
        ".BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB..",
        ".BDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDB..",
        "..BDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDB...",
        "...BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB....",
        ".MM...MMM...MMMM...MMM...MMMM...MMM...",
        "....MM...MMM....MMM...MMM....MMM...MM."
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
        ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", "..#..", "..#.." },
        ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
        ['?'] = new[] { ".###.", "#...#", "...#.", "..#..", "..#..", ".....", "..#.." },
        [':'] = new[] { ".....", "..#..", "..#..", ".....", "..#..", "..#..", "....." },
        ['/'] = new[] { "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#...." },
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
        if (Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            Vector3 aligned = new Vector3(camPos.x, camPos.y, 0f);
            if (titleRenderer != null)
            {
                titleRenderer.transform.position = aligned;
            }
            if (customBgRenderer != null)
            {
                customBgRenderer.transform.position = aligned;
            }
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

    public void SetExitConfirmationState(bool isOpen, int selectedIndex, int hoveredIndex)
    {
        if (showingExitConfirmation != isOpen ||
            confirmSelectedIndex != selectedIndex ||
            confirmHoveredIndex != hoveredIndex)
        {
            showingExitConfirmation = isOpen;
            confirmSelectedIndex = selectedIndex;
            confirmHoveredIndex = hoveredIndex;
            isDirty = true;
        }
    }

    public int GetOptionAtWorldPoint(Vector3 worldPoint)
    {
        Vector2Int pixel = WorldToScreenPixel(worldPoint);

        if (playButtonRect.Contains(pixel))
        {
            return TitleScreenController.OptionPlay;
        }
        if (tutorialButtonRect.Contains(pixel))
        {
            return TitleScreenController.OptionTutorial;
        }
        if (exitButtonRect.Contains(pixel))
        {
            return TitleScreenController.OptionExit;
        }
        return -1;
    }

    public int GetConfirmOptionAtWorldPoint(Vector3 worldPoint)
    {
        Vector2Int pixel = WorldToScreenPixel(worldPoint);

        if (confirmNoButtonRect.Contains(pixel))
        {
            return TitleScreenController.ConfirmNo;
        }
        if (confirmYesButtonRect.Contains(pixel))
        {
            return TitleScreenController.ConfirmYes;
        }
        return -1;
    }

    private Vector2Int WorldToScreenPixel(Vector3 worldPoint)
    {
        Vector3 camPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        float px = (worldPoint.x - camPos.x) * PixelsPerUnit + ScreenWidth / 2f;
        float py = (worldPoint.y - camPos.y) * PixelsPerUnit + ScreenHeight / 2f;
        return new Vector2Int(Mathf.FloorToInt(px), Mathf.FloorToInt(py));
    }

    public void Redraw()
    {
        EnsureCanvasSprite();
        SyncCustomBackground();

        bool hasCustomBg = customBackgroundSprite != null;
        Color32 baseFill = hasCustomBg ? Transparent : Black;

        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = baseFill;
        }

        if (!hasCustomBg)
        {
            DrawVintageBackgroundPattern();
        }

        DrawCinemaFrame();
        DrawTitleHeader();

        if (!hasCustomBg)
        {
            DrawSteamboatIllustration();
        }

        DrawMenuButtons();
        DrawFooterHints();

        if (showingExitConfirmation)
        {
            DrawExitConfirmationModal();
        }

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

        if (titleRenderer == null)
        {
            Transform existing = transform.Find("PixelPerfectTitleLayer");
            GameObject layerGo = existing != null ? existing.gameObject : new GameObject("PixelPerfectTitleLayer");
            layerGo.transform.SetParent(transform, false);
            layerGo.transform.position = Vector3.zero;

            titleRenderer = layerGo.GetComponent<SpriteRenderer>();
            if (titleRenderer == null)
            {
                titleRenderer = layerGo.AddComponent<SpriteRenderer>();
            }

            titleRenderer.sortingOrder = 100;
        }

        if (needsNewTexture || titleRenderer.sprite == null ||
            Mathf.RoundToInt(titleRenderer.sprite.rect.width) != ScreenWidth ||
            Mathf.RoundToInt(titleRenderer.sprite.rect.height) != ScreenHeight)
        {
            titleRenderer.sprite = Sprite.Create(
                screenTexture,
                new Rect(0, 0, ScreenWidth, ScreenHeight),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit
            );
        }
    }

    private void SyncCustomBackground()
    {
        if (customBackgroundSprite == null)
        {
            if (customBgRenderer != null)
            {
                customBgRenderer.enabled = false;
            }
            return;
        }

        if (customBgRenderer == null)
        {
            Transform existing = transform.Find("CustomBackgroundLayer");
            GameObject bgGo = existing != null ? existing.gameObject : new GameObject("CustomBackgroundLayer");
            bgGo.transform.SetParent(transform, false);
            bgGo.transform.position = Vector3.zero;

            customBgRenderer = bgGo.GetComponent<SpriteRenderer>();
            if (customBgRenderer == null)
            {
                customBgRenderer = bgGo.AddComponent<SpriteRenderer>();
            }

            customBgRenderer.sortingOrder = 50;
        }

        customBgRenderer.enabled = true;
        customBgRenderer.sprite = customBackgroundSprite;
    }

    private void DrawVintageBackgroundPattern()
    {
        // Fundo escuro estilo tela de projetor 1928 com leve degradê em faixas horizontais
        DrawRect(12, 12, ScreenWidth - 24, ScreenHeight - 24, DeepGray);
        DrawRect(18, 18, ScreenWidth - 36, ScreenHeight - 36, Black);
    }

    private void DrawCinemaFrame()
    {
        // Moldura dupla estilo intertítulo de filme mudo dos anos 1920
        DrawBorder(6, 6, ScreenWidth - 12, ScreenHeight - 12, White);
        DrawBorder(9, 9, ScreenWidth - 18, ScreenHeight - 18, DarkGray);
        DrawBorder(11, 11, ScreenWidth - 22, ScreenHeight - 22, MidGray);

        // Cantoneiras decorativas nos 4 cantos
        DrawCornerOrnament(11, 11, 1, 1);
        DrawCornerOrnament(ScreenWidth - 12, 11, -1, 1);
        DrawCornerOrnament(11, ScreenHeight - 12, 1, -1);
        DrawCornerOrnament(ScreenWidth - 12, ScreenHeight - 12, -1, -1);
    }

    private void DrawCornerOrnament(int cx, int cy, int dx, int dy)
    {
        for (int i = 0; i < 6; i++)
        {
            SetPixelSafe(cx + dx * i, cy + dy * 5, White);
            SetPixelSafe(cx + dx * 5, cy + dy * i, White);
        }
        DrawRect(
            dx > 0 ? cx + 2 : cx - 4,
            dy > 0 ? cy + 2 : cy - 4,
            3, 3, LightGray
        );
    }

    private void DrawTitleHeader()
    {
        // Selo superior retrô
        DrawCenteredText("STEAMBOAT ARCADE", 286, MidGray, 1);
        DrawRect(42, 280, ScreenWidth - 84, 1, DarkGray);

        // Título principal: DONKEY PILOT em pixel-art 3x com sombra projetada
        DrawCenteredTextWithShadow("DONKEY", 244, White, DarkGray, 3, 2);
        DrawCenteredTextWithShadow("PILOT", 214, LightGray, DarkGray, 3, 2);

        // Linha divisória inferior do título
        DrawRect(52, 204, ScreenWidth - 104, 1, MidGray);
        DrawCenteredText("EST. 1928", 192, MidGray, 1);
    }

    private void DrawSteamboatIllustration()
    {
        int scale = 2;
        int boatW = SteamboatRows[0].Length * scale;
        int boatH = SteamboatRows.Length * scale;
        int startX = (ScreenWidth - boatW) / 2;
        int startY = 130;

        // Nuvens de fumaça saindo das duas chaminés com animação suave (defasadas)
        int puffPhase = Application.isPlaying ? (animFrame / 2) % 8 : 0;
        int puffPhase2 = Application.isPlaying ? ((animFrame / 2) + 4) % 8 : 2;

        int mainChimneyX = startX + 20 * scale;
        int mainChimneyTopY = startY + boatH + 2;
        DrawSmokePuff(mainChimneyX + (puffPhase / 2), mainChimneyTopY + puffPhase, 3, LightGray);
        DrawSmokePuff(mainChimneyX + 6 + (puffPhase2 / 2), mainChimneyTopY + 8 + puffPhase2, 4, MidGray);
        DrawSmokePuff(mainChimneyX + 13 + (puffPhase / 2), mainChimneyTopY + 16 + (puffPhase / 2), 3, DarkGray);

        int smallChimneyX = startX + 13 * scale;
        int smallChimneyTopY = startY + boatH;
        DrawSmokePuff(smallChimneyX + (puffPhase2 / 2), smallChimneyTopY + puffPhase2, 2, LightGray);
        DrawSmokePuff(smallChimneyX + 4 + (puffPhase / 2), smallChimneyTopY + 7 + puffPhase, 3, MidGray);

        for (int r = 0; r < SteamboatRows.Length; r++)
        {
            string row = SteamboatRows[r];
            int py = startY + (SteamboatRows.Length - 1 - r) * scale;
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

    private void DrawSmokePuff(int cx, int cy, int radius, Color32 color)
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

    private void DrawMenuButtons()
    {
        bool menuInteractive = !showingExitConfirmation;

        DrawMenuButton(
            playButtonRect,
            "JOGAR",
            scale: 2,
            isSelected: menuInteractive && selectedOptionIndex == TitleScreenController.OptionPlay,
            isHovered: menuInteractive && hoveredOptionIndex == TitleScreenController.OptionPlay
        );

        DrawMenuButton(
            tutorialButtonRect,
            "TUTORIAL",
            scale: 1,
            isSelected: menuInteractive && selectedOptionIndex == TitleScreenController.OptionTutorial,
            isHovered: menuInteractive && hoveredOptionIndex == TitleScreenController.OptionTutorial
        );

        DrawMenuButton(
            exitButtonRect,
            "SAIR",
            scale: 1,
            isSelected: menuInteractive && selectedOptionIndex == TitleScreenController.OptionExit,
            isHovered: menuInteractive && hoveredOptionIndex == TitleScreenController.OptionExit
        );
    }

    private void DrawMenuButton(RectInt rect, string text, int scale, bool isSelected, bool isHovered)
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

        // Sombra do botão
        DrawRect(x + 2, y - 2, w, h, DarkGray);

        // Corpo e borda dupla
        DrawRect(x, y, w, h, fillColor);
        DrawBorder(x, y, w, h, borderColor);
        DrawBorder(x + 2, y + 2, w - 4, h - 4, innerBorder);

        bool showArrows = isSelected && (!Application.isPlaying || (animFrame / 5) % 2 == 0 || isHovered);
        string label = showArrows ? $"> {text} <" : $"  {text}  ";
        int textW = MeasureTextWidth(label, scale);
        int textH = 7 * scale;
        int tx = x + (w - textW) / 2;
        int ty = y + (h - textH) / 2;

        if (!isHovered)
        {
            DrawText(label, tx + 1, ty - 1, Black, scale);
        }
        DrawText(label, tx, ty, textColor, scale);
    }

    private void DrawFooterHints()
    {
        DrawCenteredText("CLIQUE OU APERTE PULO", 33, LightGray, 1);
        DrawCenteredText("UNB FCTE", 22, MidGray, 1);
    }

    private void DrawExitConfirmationModal()
    {
        // Escurece o fundo da tela de título para destacar a confirmação
        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            Color32 c = pixelBuffer[i];
            pixelBuffer[i] = new Color32((byte)(c.r / 4), (byte)(c.g / 4), (byte)(c.b / 4), 255);
        }

        const int boxX = 30;
        const int boxY = 108;
        const int boxW = 196;
        const int boxH = 104;

        DrawRect(boxX + 3, boxY - 3, boxW, boxH, Black);
        DrawRect(boxX, boxY, boxW, boxH, Black);
        DrawBorder(boxX, boxY, boxW, boxH, White);
        DrawBorder(boxX + 2, boxY + 2, boxW - 4, boxH - 4, DarkGray);
        DrawBorder(boxX + 4, boxY + 4, boxW - 8, boxH - 8, MidGray);

        DrawCenteredTextWithShadow("SAIR DO JOGO?", 188, White, DarkGray, 1, 1);
        DrawRect(54, 180, ScreenWidth - 108, 1, DarkGray);
        DrawCenteredText("DESEJA REALMENTE FECHAR?", 160, LightGray, 1);

        DrawMenuButton(
            confirmNoButtonRect,
            "NAO",
            scale: 1,
            isSelected: confirmSelectedIndex == TitleScreenController.ConfirmNo,
            isHovered: confirmHoveredIndex == TitleScreenController.ConfirmNo
        );

        DrawMenuButton(
            confirmYesButtonRect,
            "SIM",
            scale: 1,
            isSelected: confirmSelectedIndex == TitleScreenController.ConfirmYes,
            isHovered: confirmHoveredIndex == TitleScreenController.ConfirmYes
        );
    }

    private void DrawVintageFilmOverlay()
    {
        // Risco vertical fino típico de película 1920s (aparece intermitentemente)
        int seed = animFrame * 7919 + 137;
        if (seed % 3 == 0)
        {
            int scratchX = 16 + Mathf.Abs((seed * 31) % (ScreenWidth - 32));
            for (int y = 14; y < ScreenHeight - 14; y += 2)
            {
                SetPixelSafe(scratchX, y, DarkGray);
            }
        }

        // Grãos discretos de película
        for (int i = 0; i < 24; i++)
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
