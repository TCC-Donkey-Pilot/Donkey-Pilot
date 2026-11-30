using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: renderiza a tela de loading/créditos iniciais (RF01) diretamente
// na grade nativa Pixel Perfect 4:5 (256x320, 16 PPU) na estética monocromática inspirada
// em Steamboat Willie (1928), exibindo o símbolo geométrico da UnB, os retratos pixel-art
// e nomes dos estudantes e do orientador, além da barra de carregamento retrô.
[ExecuteAlways]
public class LoadingScreenView : MonoBehaviour
{
    public const int ScreenWidth = 256;
    public const int ScreenHeight = 320;
    public const float PixelsPerUnit = 16f;

    private const int PortraitBoxSize = 48;

    [Header("Retratos Pixel Art (48x48, Read/Write habilitado)")]
    public Texture2D portraitPedro;
    public Texture2D portraitAlexandre;
    public Texture2D portraitEduardo;

    [Header("Estética de Filme Antigo (Steamboat Willie)")]
    public bool enableVintageFilmEffect = true;
    [Range(4f, 24f)]
    public float filmAnimationFps = 12f;

    private Texture2D screenTexture;
    private Color32[] pixelBuffer;
    private SpriteRenderer screenRenderer;

    private Texture2D cachedPedroTex;
    private Color32[] cachedPedroPixels;
    private Texture2D cachedAlexandreTex;
    private Color32[] cachedAlexandrePixels;
    private Texture2D cachedEduardoTex;
    private Color32[] cachedEduardoPixels;

    private float loadingProgress = 0.65f;
    private bool skipAvailable;
    private bool isDirty = true;
    private float animTimer;
    private int animFrame;

    private static readonly Color32 Black = new Color32(18, 18, 18, 255);
    private static readonly Color32 DeepGray = new Color32(34, 34, 34, 255);
    private static readonly Color32 DarkGray = new Color32(68, 68, 68, 255);
    private static readonly Color32 MidGray = new Color32(138, 138, 138, 255);
    private static readonly Color32 LightGray = new Color32(198, 198, 198, 255);
    private static readonly Color32 White = new Color32(245, 245, 245, 255);

    // Símbolo oficial da UnB (Aloísio Magalhães, 56x28 px, proporção 2:1)
    // 'D' = azul UnB (cinza escuro), 'M' = verde UnB (cinza médio), 'W' = eixos brancos
    private static readonly string[] UnbLogoRows =
    {
        "DDDDDDDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDDDDDDD",
        "DDDDDDDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDDDDDDD",
        "WDDDDDDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDDDDDDW",
        "WWDDDDDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDDDDDWW",
        "MWWDDDDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDDDDWWM",
        "MMWWWDDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDDWWWMM",
        "MMMWWWDDDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDDDWWWMMM",
        "MMMMMWWWDDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDDWWWMMMMM",
        "MMMMMMWWWDDDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDDDWWWMMMMMM",
        "MMMMMMMMWWWDDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDDWWWMMMMMMMM",
        "MMMMMMMMMWWWDDDDDDDDDDDDDDDWWDDDDDDDDDDDDDDDWWWMMMMMMMMM",
        "MMMMMMMMMMMWWWDDDDDDDDDDDDDWWDDDDDDDDDDDDDWWWMMMMMMMMMMM",
        "MMMMMMMMMMMMWWWDDDDDDDDDDDDWWDDDDDDDDDDDDWWWMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMWWWDDDDDDDDDDWWDDDDDDDDDDWWWMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMWWWWDDDDDDDWWDDDDDDDWWWWMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMWWWWWWWDDWWDDWWWWWWWMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMWWWWWWWWWWWWWWMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM",
        "MMMMMMMMMMMMMMMMMMMMMMMMMMMWWMMMMMMMMMMMMMMMMMMMMMMMMMMM"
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
        ['-'] = new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." },
        ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", "..#..", "..#.." },
        ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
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
        InvalidatePortraitCache();
        isDirty = true;
    }

    private void OnValidate()
    {
        InvalidatePortraitCache();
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

    public void SetLoadingState(float progress01, bool canSkip)
    {
        float clamped = Mathf.Clamp01(progress01);
        if (Mathf.Abs(loadingProgress - clamped) > 0.005f || skipAvailable != canSkip)
        {
            loadingProgress = clamped;
            skipAvailable = canSkip;
            isDirty = true;
        }
    }

    public void Redraw()
    {
        EnsureCanvasSprite();
        RefreshPortraitCachesIfNeeded();

        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = Black;
        }

        DrawBackground();
        DrawCinemaFrame();
        DrawUnbHeader();
        DrawStudentsSection();
        DrawAdvisorSection();
        DrawLoadingBarSection();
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
            Transform existing = transform.Find("PixelPerfectLoadingLayer");
            GameObject layerGo = existing != null ? existing.gameObject : new GameObject("PixelPerfectLoadingLayer");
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

    private void InvalidatePortraitCache()
    {
        cachedPedroTex = null;
        cachedPedroPixels = null;
        cachedAlexandreTex = null;
        cachedAlexandrePixels = null;
        cachedEduardoTex = null;
        cachedEduardoPixels = null;
    }

    private void RefreshPortraitCachesIfNeeded()
    {
        RefreshSingleCache(portraitPedro, ref cachedPedroTex, ref cachedPedroPixels);
        RefreshSingleCache(portraitAlexandre, ref cachedAlexandreTex, ref cachedAlexandrePixels);
        RefreshSingleCache(portraitEduardo, ref cachedEduardoTex, ref cachedEduardoPixels);
    }

    private static void RefreshSingleCache(Texture2D source, ref Texture2D cachedTex, ref Color32[] cachedPixels)
    {
        if (source == cachedTex && (source == null || cachedPixels != null))
        {
            return;
        }

        cachedTex = source;
        if (source != null && source.isReadable)
        {
            cachedPixels = source.GetPixels32();
        }
        else
        {
            cachedPixels = null;
        }
    }

    private void DrawBackground()
    {
        DrawRect(12, 12, ScreenWidth - 24, ScreenHeight - 24, DeepGray);
        DrawRect(16, 16, ScreenWidth - 32, ScreenHeight - 32, Black);
    }

    private void DrawCinemaFrame()
    {
        DrawBorder(6, 6, ScreenWidth - 12, ScreenHeight - 12, White);
        DrawBorder(9, 9, ScreenWidth - 18, ScreenHeight - 18, DarkGray);
        DrawBorder(11, 11, ScreenWidth - 22, ScreenHeight - 22, MidGray);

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

    private void DrawUnbHeader()
    {
        // Símbolo geométrico oficial da UnB (Aloísio Magalhães, 56x28 px, proporção 2:1)
        DrawUnbEmblem((ScreenWidth - 56) / 2, 266);

        DrawCenteredText("UNIVERSIDADE DE BRASILIA", ScreenWidth / 2, 253, White, 1);
        DrawCenteredText("FCTE - TCC", ScreenWidth / 2, 242, MidGray, 1);
        DrawRect(36, 235, ScreenWidth - 72, 1, DarkGray);
    }

    private void DrawUnbEmblem(int originX, int originY)
    {
        int logoH = UnbLogoRows.Length;
        int logoW = UnbLogoRows[0].Length;

        for (int r = 0; r < logoH; r++)
        {
            string row = UnbLogoRows[r];
            int uy = originY + (logoH - 1 - r);
            for (int c = 0; c < logoW; c++)
            {
                Color32 color = row[c] switch
                {
                    'W' => White,
                    'M' => MidGray,
                    _ => DarkGray
                };
                SetPixelSafe(originX + c, uy, color);
            }
        }
    }

    private void DrawStudentsSection()
    {
        DrawCenteredText("DESENVOLVEDORES", ScreenWidth / 2, 223, LightGray, 1);

        DrawPortraitCard(74, 167, portraitPedro, cachedPedroPixels, "PEDRO LOPES");
        DrawPortraitCard(182, 167, portraitAlexandre, cachedAlexandrePixels, "ALEXANDRE JR");

        DrawRect(54, 148, ScreenWidth - 108, 1, DarkGray);
    }

    private void DrawAdvisorSection()
    {
        DrawCenteredText("ORIENTADOR", ScreenWidth / 2, 136, LightGray, 1);

        DrawPortraitCard(ScreenWidth / 2, 80, portraitEduardo, cachedEduardoPixels, "EDUARDO PALMEIRA");
    }

    private void DrawPortraitCard(int centerX, int frameBottomY, Texture2D texture, Color32[] pixels, string personName)
    {
        const int frameSize = PortraitBoxSize + 4; // 52x52
        int frameX = centerX - frameSize / 2;

        // Sombra discreta estilo cartão de cinema
        DrawRect(frameX + 2, frameBottomY - 2, frameSize, frameSize, DeepGray);

        // Fundo do retrato e moldura dupla
        DrawRect(frameX, frameBottomY, frameSize, frameSize, Black);
        DrawBorder(frameX, frameBottomY, frameSize, frameSize, White);
        DrawBorder(frameX + 1, frameBottomY + 1, frameSize - 2, frameSize - 2, DarkGray);

        int portraitX = frameX + 2;
        int portraitY = frameBottomY + 2;

        if (texture != null && pixels != null && texture.width > 0 && texture.height > 0)
        {
            BlitPortraitPixels(pixels, texture.width, texture.height, portraitX, portraitY, PortraitBoxSize);
        }
        else
        {
            DrawFallbackSilhouette(portraitX, portraitY, PortraitBoxSize);
        }

        DrawCenteredText(personName, centerX, frameBottomY - 11, White, 1);
    }

    private void BlitPortraitPixels(Color32[] pixels, int srcW, int srcH, int dstX, int dstY, int boxSize)
    {
        if (srcW == boxSize && srcH == boxSize)
        {
            for (int py = 0; py < srcH; py++)
            {
                int row = py * srcW;
                for (int px = 0; px < srcW; px++)
                {
                    Color32 c = pixels[row + px];
                    if (c.a > 128)
                    {
                        SetPixelSafe(dstX + px, dstY + py, c);
                    }
                }
            }
            return;
        }

        for (int py = 0; py < boxSize; py++)
        {
            int sy = Mathf.Clamp((py * srcH) / boxSize, 0, srcH - 1);
            int row = sy * srcW;
            for (int px = 0; px < boxSize; px++)
            {
                int sx = Mathf.Clamp((px * srcW) / boxSize, 0, srcW - 1);
                Color32 c = pixels[row + sx];
                if (c.a > 128)
                {
                    SetPixelSafe(dstX + px, dstY + py, c);
                }
            }
        }
    }

    private void DrawFallbackSilhouette(int x, int y, int size)
    {
        int cx = x + size / 2;
        int cy = y + size / 2;
        for (int dy = -12; dy <= 12; dy++)
        {
            for (int dx = -10; dx <= 10; dx++)
            {
                if ((dx * dx) / 100f + (dy * dy) / 144f <= 1f)
                {
                    SetPixelSafe(cx + dx, cy + dy, DarkGray);
                }
            }
        }
    }

    private void DrawLoadingBarSection()
    {
        int dotCount = Application.isPlaying ? ((animFrame / 4) % 3) + 1 : 3;
        string dots = new string('.', dotCount);
        DrawCenteredText("CARREGANDO" + dots, ScreenWidth / 2, 51, LightGray, 1);

        int barX = 48;
        int barY = 37;
        int barW = 160;
        int barH = 10;

        DrawRect(barX, barY, barW, barH, Black);
        DrawBorder(barX, barY, barW, barH, White);
        DrawBorder(barX + 1, barY + 1, barW - 2, barH - 2, DarkGray);

        float displayProgress = Application.isPlaying ? loadingProgress : 0.65f;
        const int totalSegments = 19;
        int filledSegments = Mathf.Clamp(Mathf.RoundToInt(displayProgress * totalSegments), 0, totalSegments);

        for (int i = 0; i < filledSegments; i++)
        {
            int sx = barX + 4 + i * 8;
            Color32 segColor = (i == filledSegments - 1 && Application.isPlaying) ? LightGray : White;
            DrawRect(sx, barY + 3, 6, 4, segColor);
        }
    }

    private void DrawFooterHint()
    {
        bool blink = !Application.isPlaying || (skipAvailable && (animFrame / 6) % 2 == 0);
        Color32 hintColor = blink ? MidGray : DarkGray;
        DrawCenteredText("CLIQUE OU APERTE PULO", ScreenWidth / 2, 22, hintColor, 1);
    }

    private void DrawVintageFilmOverlay()
    {
        int seed = animFrame * 7919 + 137;
        if (seed % 3 == 0)
        {
            int scratchX = 16 + Mathf.Abs((seed * 31) % (ScreenWidth - 32));
            for (int y = 14; y < ScreenHeight - 14; y += 2)
            {
                SetPixelSafe(scratchX, y, DarkGray);
            }
        }

        for (int i = 0; i < 20; i++)
        {
            int h = (seed + i * 265443576) & 0x7FFFFFFF;
            int gx = 12 + (h % (ScreenWidth - 24));
            int gy = 12 + ((h / 257) % (ScreenHeight - 24));
            SetPixelSafe(gx, gy, (i % 2 == 0) ? DarkGray : MidGray);
        }
    }

    private void DrawCenteredText(string text, int centerX, int y, Color32 color, int scale)
    {
        int width = MeasureTextWidth(text, scale);
        int x = centerX - width / 2;
        DrawText(text, x, y, color, scale);
    }

    private static int MeasureTextWidth(string text, int scale)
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
