using System.Collections.Generic;
using UnityEngine;

// Camada de Apresentação: renderiza o HUD diretamente na grade nativa Pixel Perfect (256x320,
// 16 PPU) usando um SpriteRenderer com textura Point-filtered.
// Fiel à imagem de referência e ao arcade clássico de 1981:
// - Canto superior direito:
//   1. Box do BONUS (moldura retangular com "BONUS" no topo e valor numérico embaixo)
//   2. Pontuação (SCORE de 4 dígitos)
//   3. Ícones pixel-art das vidas
// - Tela de Resultados (RF21 / RF22) ao fim da partida (Vitória ou Game Over):
//   exibe vencedor, pontuação final, tempo total, vidas restantes e botões interativos
//   "JOGAR NOVAMENTE" e "SAIR" (controle arcade, teclado e mouse).
[ExecuteAlways]
public class GameHUD : MonoBehaviour
{
    public const int ScreenWidth = 256;
    public const int ScreenHeight = 320;
    public const float PixelsPerUnit = 16f;

    private const int ResultOptionPlayAgain = 0;
    private const int ResultOptionExit = 1;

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

    [Header("Tela de Resultados (RF21 / RF22)")]
    public RectInt playAgainButtonRect = new RectInt(44, 92, 168, 24);
    public RectInt exitButtonRect = new RectInt(44, 60, 168, 22);
    [Tooltip("Atraso mínimo em segundos antes de aceitar confirmação na tela de resultados")]
    public float resultsInputDelay = 0.45f;
    [Range(4f, 24f)]
    public float resultsAnimationFps = 12f;

    private int displayedLives = 3;
    private int displayedMaxLives = 3;
    private int displayedScore = 0;
    private int displayedPlayer2Score = 0;
    private int displayedBarrelsLaunched = 0;
    private int displayedBonus = 5000;
    private float displayedMatchSeconds = 0f;
    private bool isInfiniteMode = true;
    private GameState displayedState = GameState.WaitingForFirstBarrel;
    private bool isDirty = true;

    private int selectedResultOption = ResultOptionPlayAgain;
    private int hoveredResultOption = -1;
    private bool verticalAxisHeld;
    private float resultsOpenTimer;
    private float resultsAnimTimer;
    private int resultsAnimFrame;

    private Texture2D hudTexture;
    private Color32[] pixelBuffer;
    private SpriteRenderer hudRenderer;

    private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
    private static readonly Color32 BackdropDim = new Color32(14, 14, 14, 215);
    private static readonly Color32 Black = new Color32(18, 18, 18, 255);
    private static readonly Color32 DeepGray = new Color32(34, 34, 34, 255);
    private static readonly Color32 DarkGray = new Color32(58, 58, 58, 255);
    private static readonly Color32 MidGray = new Color32(140, 140, 140, 255);
    private static readonly Color32 LightGray = new Color32(198, 198, 198, 255);
    private static readonly Color32 White = new Color32(245, 245, 245, 255);

    private bool IsShowingResults => displayedState == GameState.Victory || displayedState == GameState.GameOver;

    // Ícone 10x9 das vidas do Tico extraído 1:1 do sprite "vida" em Assets/Sprites/spritesheet_v0.png:
    // "." = transparente, "B" = preto (27,27,27), "L" = cinza claro (180,180,180), "W" = branco (255,255,255)
    private static readonly string[] LifeIconRows =
    {
        "...BB.....",
        "....WB....",
        ".BB.WW.BB.",
        "BBBBLWBBBB",
        "BBBLLLBBBB",
        ".BLWWWWBB.",
        "..WBWBWW..",
        "..WBWBWL..",
        ".BWWWWL..."
    };

    // Ícone 9x7 de troféu retrô para a faixa de vencedor da tela de resultados
    private static readonly string[] TrophyIconRows =
    {
        ".WWWWWWW.",
        "WWMWWWMWW",
        "W.WWWWW.W",
        "..WWWWW..",
        "...WWW...",
        "....W....",
        "..WWWWW.."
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
        ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", "..#..", "..#.." },
        ['/'] = new[] { "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#...." },
        ['+'] = new[] { ".....", "..#..", "..#..", "#####", "..#..", "..#..", "....." },
        ['>'] = new[] { "#....", ".#...", "..#..", "...#.", "..#..", ".#...", "#...." },
        ['<'] = new[] { "....#", "...#.", "..#..", ".#...", "..#..", "...#.", "....#" },
        ['['] = new[] { ".###.", ".#...", ".#...", ".#...", ".#...", ".#...", ".###." },
        [']'] = new[] { ".###.", "...#.", "...#.", "...#.", "...#.", "...#.", ".###." },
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
            GameManager.Instance.OnPlayer2ScoreChanged -= HandlePlayer2ScoreChanged;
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

    private void Update()
    {
        if (!Application.isPlaying || !IsShowingResults)
        {
            return;
        }

        resultsOpenTimer += Time.deltaTime;

        float step = 1f / Mathf.Max(1f, resultsAnimationFps);
        resultsAnimTimer += Time.deltaTime;
        if (resultsAnimTimer >= step)
        {
            resultsAnimTimer -= step;
            resultsAnimFrame++;
            isDirty = true;
        }

        HandleResultsNavigationInput();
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
            bool enteringResults = !IsShowingResults &&
                (GameManager.Instance.State == GameState.Victory || GameManager.Instance.State == GameState.GameOver);

            if (displayedLives != GameManager.Instance.CurrentLives ||
                displayedMaxLives != GameManager.Instance.maxLives ||
                displayedScore != GameManager.Instance.Score ||
                displayedPlayer2Score != GameManager.Instance.Player2Score ||
                displayedBarrelsLaunched != GameManager.Instance.BarrelsLaunched ||
                displayedBonus != GameManager.Instance.BonusTimer ||
                isInfiniteMode != GameManager.Instance.infiniteLives ||
                displayedState != GameManager.Instance.State)
            {
                displayedLives = GameManager.Instance.CurrentLives;
                displayedMaxLives = GameManager.Instance.maxLives;
                displayedScore = GameManager.Instance.Score;
                displayedPlayer2Score = GameManager.Instance.Player2Score;
                displayedBarrelsLaunched = GameManager.Instance.BarrelsLaunched;
                displayedBonus = GameManager.Instance.BonusTimer;
                isInfiniteMode = GameManager.Instance.infiniteLives;
                displayedState = GameManager.Instance.State;

                if (enteringResults)
                {
                    OnEnteredResultsScreen();
                }

                isDirty = true;
            }
        }

        if (isDirty)
        {
            RedrawHUD();
            isDirty = false;
        }
    }

    private void OnEnteredResultsScreen()
    {
        if (GameManager.Instance != null)
        {
            displayedMatchSeconds = GameManager.Instance.MatchElapsedSeconds;
            displayedMaxLives = GameManager.Instance.maxLives;
            displayedScore = GameManager.Instance.Score;
            displayedPlayer2Score = GameManager.Instance.Player2Score;
            displayedBarrelsLaunched = GameManager.Instance.BarrelsLaunched;
        }
        else
        {
            displayedMatchSeconds = 0f;
            displayedMaxLives = 3;
        }
        selectedResultOption = ResultOptionPlayAgain;
        hoveredResultOption = -1;
        verticalAxisHeld = true;
        resultsOpenTimer = 0f;
        resultsAnimTimer = 0f;
        resultsAnimFrame = 0;
        isDirty = true;
    }

    private void HandleResultsNavigationInput()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        if (resultsOpenTimer >= resultsInputDelay && Input.GetKeyDown(KeyCode.Escape))
        {
            GameManager.Instance.ReturnToTitleScene();
            return;
        }

        int previousSelected = selectedResultOption;
        int previousHovered = hoveredResultOption;

        float vertical = GameInput.GetAxis("Vertical", raw: true);
        bool pressedUp = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
        bool pressedDown = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);

        if (pressedUp)
        {
            selectedResultOption = ResultOptionPlayAgain;
            verticalAxisHeld = true;
        }
        else if (pressedDown)
        {
            selectedResultOption = ResultOptionExit;
            verticalAxisHeld = true;
        }
        else if (Mathf.Abs(vertical) > 0.5f)
        {
            if (!verticalAxisHeld)
            {
                selectedResultOption = vertical > 0f ? ResultOptionPlayAgain : ResultOptionExit;
                verticalAxisHeld = true;
            }
        }
        else
        {
            verticalAxisHeld = false;
        }

        hoveredResultOption = GetResultOptionAtMouse();
        if (hoveredResultOption >= 0)
        {
            selectedResultOption = hoveredResultOption;
        }

        if (selectedResultOption != previousSelected)
        {
            AudioManager.Instance?.PlayMenuNavigate();
        }

        if (selectedResultOption != previousSelected || hoveredResultOption != previousHovered)
        {
            isDirty = true;
        }

        if (resultsOpenTimer < resultsInputDelay)
        {
            return;
        }

        bool clickedOption = hoveredResultOption >= 0 && Input.GetMouseButtonDown(0);
        bool pressedConfirm = GameInput.GetJumpDown() ||
                              Input.GetKeyDown(KeyCode.Return) ||
                              Input.GetKeyDown(KeyCode.KeypadEnter) ||
                              Input.GetKeyDown(KeyCode.Space);

        if (clickedOption)
        {
            ActivateResultOption(hoveredResultOption);
        }
        else if (pressedConfirm)
        {
            ActivateResultOption(selectedResultOption);
        }
    }

    private int GetResultOptionAtMouse()
    {
        if (Camera.main == null)
        {
            return -1;
        }

        Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(CRTFilter.ScreenToGameCamera(Input.mousePosition));
        Vector3 camPos = Camera.main.transform.position;
        float px = (mouseWorld.x - camPos.x) * PixelsPerUnit + ScreenWidth / 2f;
        float py = (mouseWorld.y - camPos.y) * PixelsPerUnit + ScreenHeight / 2f;
        Vector2Int pixel = new Vector2Int(Mathf.FloorToInt(px), Mathf.FloorToInt(py));

        if (playAgainButtonRect.Contains(pixel))
        {
            return ResultOptionPlayAgain;
        }
        if (exitButtonRect.Contains(pixel))
        {
            return ResultOptionExit;
        }
        return -1;
    }

    private void ActivateResultOption(int optionIndex)
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        AudioManager.Instance?.PlayMenuClick();

        if (optionIndex == ResultOptionExit)
        {
            GameManager.Instance.ReturnToTitleScene();
        }
        else
        {
            GameManager.Instance.RestartGame();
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
        GameManager.Instance.OnPlayer2ScoreChanged -= HandlePlayer2ScoreChanged;
        GameManager.Instance.OnBonusChanged -= HandleBonusChanged;
        GameManager.Instance.OnMatchStarted -= HandleMatchStarted;
        GameManager.Instance.OnGameOver -= HandleGameOver;
        GameManager.Instance.OnVictory -= HandleVictory;
        GameManager.Instance.OnGameRestarted -= HandleGameRestarted;

        GameManager.Instance.OnLivesChanged += HandleLivesChanged;
        GameManager.Instance.OnScoreChanged += HandleScoreChanged;
        GameManager.Instance.OnPlayer2ScoreChanged += HandlePlayer2ScoreChanged;
        GameManager.Instance.OnBonusChanged += HandleBonusChanged;
        GameManager.Instance.OnMatchStarted += HandleMatchStarted;
        GameManager.Instance.OnGameOver += HandleGameOver;
        GameManager.Instance.OnVictory += HandleVictory;
        GameManager.Instance.OnGameRestarted += HandleGameRestarted;

        displayedLives = GameManager.Instance.CurrentLives;
        displayedMaxLives = GameManager.Instance.maxLives;
        displayedScore = GameManager.Instance.Score;
        displayedPlayer2Score = GameManager.Instance.Player2Score;
        displayedBarrelsLaunched = GameManager.Instance.BarrelsLaunched;
        displayedBonus = GameManager.Instance.BonusTimer;
        displayedMatchSeconds = GameManager.Instance.MatchElapsedSeconds;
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

    private void HandlePlayer2ScoreChanged(int newScore)
    {
        displayedPlayer2Score = newScore;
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
        OnEnteredResultsScreen();
    }

    private void HandleVictory()
    {
        displayedState = GameState.Victory;
        OnEnteredResultsScreen();
    }

    private void HandleGameRestarted()
    {
        displayedState = GameManager.Instance != null ? GameManager.Instance.State : GameState.WaitingForFirstBarrel;
        displayedMatchSeconds = 0f;
        displayedPlayer2Score = 0;
        displayedBarrelsLaunched = 0;
        selectedResultOption = ResultOptionPlayAgain;
        hoveredResultOption = -1;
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

        if (showHUD && !IsShowingResults)
        {
            DrawTopHUD();
        }

        if (Application.isPlaying && displayedState == GameState.WaitingForFirstBarrel)
        {
            DrawWaitingStartArcadeBox();
        }
        else if (IsShowingResults)
        {
            DrawResultsScreen();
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

    // Tela de Resultados completa (RF21 / RF22): vencedor, pontuação final, tempo total,
    // vidas restantes e botões interativos "JOGAR NOVAMENTE" e "SAIR".
    private void DrawResultsScreen()
    {
        // Escurece suavemente o cenário congelado ao fundo
        for (int i = 0; i < pixelBuffer.Length; i++)
        {
            pixelBuffer[i] = BackdropDim;
        }

        const int panelX = 20;
        const int panelY = 34;
        const int panelW = 216;
        const int panelH = 252;

        // Sombra e moldura dupla estilo cinema mudo (Steamboat Willie)
        DrawRect(panelX + 3, panelY - 3, panelW, panelH, Black);
        DrawRect(panelX, panelY, panelW, panelH, Black);
        DrawBorder(panelX, panelY, panelW, panelH, White);
        DrawBorder(panelX + 2, panelY + 2, panelW - 4, panelH - 4, DarkGray);
        DrawBorder(panelX + 4, panelY + 4, panelW - 8, panelH - 8, MidGray);

        DrawCornerOrnament(panelX + 4, panelY + 4, 1, 1);
        DrawCornerOrnament(panelX + panelW - 5, panelY + 4, -1, 1);
        DrawCornerOrnament(panelX + 4, panelY + panelH - 5, 1, -1);
        DrawCornerOrnament(panelX + panelW - 5, panelY + panelH - 5, -1, -1);

        // Cabeçalho
        DrawCenteredText("FIM DE PARTIDA", 267, MidGray);
        DrawRect(42, 261, ScreenWidth - 84, 1, DarkGray);

        bool player1Won = displayedState == GameState.Victory;
        string headline = player1Won ? "VITORIA!" : "GAME OVER";
        DrawCenteredTextWithShadow(headline, 240, White, DarkGray, scale: 2, shadowOffset: 2);

        // Faixa do vencedor com ícones de troféu
        const int bannerX = 34;
        const int bannerY = 208;
        const int bannerW = 188;
        const int bannerH = 24;
        DrawRect(bannerX, bannerY, bannerW, bannerH, DeepGray);
        DrawBorder(bannerX, bannerY, bannerW, bannerH, LightGray);

        string winnerLabel = player1Won ? "VENCEDOR: TICO (J1)" : "VENCEDOR: CANO (J2)";
        DrawCenteredText(winnerLabel, bannerY + 9, White);
        DrawTrophyIcon(bannerX + 10, bannerY + 9);
        DrawTrophyIcon(bannerX + bannerW - 19, bannerY + 9);

        string subtitle = player1Won ? "CHEGOU AO TOPO DO BARCO!" : "TICO SEM VIDAS";
        DrawCenteredText(subtitle, 195, player1Won ? LightGray : MidGray);

        // Cartão de estatísticas da partida (RF21 / RF18)
        const int statsX = 34;
        const int statsY = 128;
        const int statsW = 188;
        const int statsH = 60;
        DrawRect(statsX, statsY, statsW, statsH, Black);
        DrawBorder(statsX, statsY, statsW, statsH, DarkGray);

        string timeValue = FormatElapsedTime(displayedMatchSeconds);
        if (player1Won)
        {
            string scoreValue = displayedScore.ToString("D4");
            string livesValue = isInfiniteMode ? "INF." : $"{Mathf.Clamp(displayedLives, 0, displayedMaxLives)} / {displayedMaxLives}";

            DrawStatRow("SCORE DO TICO", scoreValue, statsX + 10, statsX + statsW - 10, 173);
            DrawRect(statsX + 8, 167, statsW - 16, 1, DeepGray);
            DrawStatRow("TEMPO TOTAL", timeValue, statsX + 10, statsX + statsW - 10, 154);
            DrawRect(statsX + 8, 148, statsW - 16, 1, DeepGray);
            DrawStatRow("VIDAS REST.", livesValue, statsX + 10, statsX + statsW - 10, 135);
        }
        else
        {
            string scoreValue = displayedPlayer2Score.ToString("D4");
            string barrelsValue = displayedBarrelsLaunched.ToString();

            DrawStatRow("SCORE DO CANO", scoreValue, statsX + 10, statsX + statsW - 10, 173);
            DrawRect(statsX + 8, 167, statsW - 16, 1, DeepGray);
            DrawStatRow("TEMPO TOTAL", timeValue, statsX + 10, statsX + statsW - 10, 154);
            DrawRect(statsX + 8, 148, statsW - 16, 1, DeepGray);
            DrawStatRow("BARRIS LANCADOS", barrelsValue, statsX + 10, statsX + statsW - 10, 135);
        }

        // Botões interativos (RF22)
        DrawResultButton(
            playAgainButtonRect,
            "JOGAR NOVAMENTE",
            isSelected: selectedResultOption == ResultOptionPlayAgain,
            isHovered: hoveredResultOption == ResultOptionPlayAgain
        );

        DrawResultButton(
            exitButtonRect,
            "SAIR",
            isSelected: selectedResultOption == ResultOptionExit,
            isHovered: hoveredResultOption == ResultOptionExit
        );

        // Dica de controle no rodapé do painel
        DrawCenteredText("STICK + PULO OU CLIQUE", 44, MidGray);
    }

    private void DrawStatRow(string label, string value, int leftX, int rightX, int y)
    {
        DrawText(label, leftX, y, LightGray);
        int valueW = MeasureTextWidth(value);
        DrawText(value, rightX - valueW, y, White);
    }

    private void DrawResultButton(RectInt rect, string text, bool isSelected, bool isHovered)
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

        bool showArrows = isSelected && (!Application.isPlaying || (resultsAnimFrame / 5) % 2 == 0 || isHovered);
        string label = showArrows ? $"> {text} <" : $"  {text}  ";
        int textW = MeasureTextWidth(label);
        int tx = x + (w - textW) / 2;
        int ty = y + (h - 7) / 2;

        if (!isHovered)
        {
            DrawText(label, tx + 1, ty - 1, Black);
        }
        DrawText(label, tx, ty, textColor);
    }

    private void DrawCornerOrnament(int cx, int cy, int dx, int dy)
    {
        for (int i = 0; i < 5; i++)
        {
            SetPixelSafe(cx + dx * i, cy + dy * 4, White);
            SetPixelSafe(cx + dx * 4, cy + dy * i, White);
        }
        DrawRect(
            dx > 0 ? cx + 1 : cx - 3,
            dy > 0 ? cy + 1 : cy - 3,
            3, 3, LightGray
        );
    }

    private void DrawTrophyIcon(int startX, int startY)
    {
        int rows = TrophyIconRows.Length;
        for (int r = 0; r < rows; r++)
        {
            string row = TrophyIconRows[r];
            int py = startY + (rows - 1 - r);
            for (int c = 0; c < row.Length; c++)
            {
                char ch = row[c];
                if (ch == '.')
                {
                    continue;
                }
                SetPixelSafe(startX + c, py, ch == 'W' ? White : MidGray);
            }
        }
    }

    private static string FormatElapsedTime(float totalSeconds)
    {
        int clamped = Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
        int minutes = clamped / 60;
        int seconds = clamped % 60;
        return $"{minutes:D2}:{seconds:D2}";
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

                Color32 color = ch == 'W'
                    ? new Color32(255, 255, 255, 255)
                    : (ch == 'L' ? new Color32(180, 180, 180, 255) : new Color32(27, 27, 27, 255));
                SetPixelSafe(startX + c, py, color);
            }
        }
    }

    private void DrawCenteredTextWithShadow(string text, int y, Color32 mainColor, Color32 shadowColor, int scale = 1, int shadowOffset = 1)
    {
        int width = MeasureTextWidth(text, scale);
        int x = (ScreenWidth - width) / 2;
        DrawText(text, x + shadowOffset, y - shadowOffset, shadowColor, scale);
        DrawText(text, x, y, mainColor, scale);
    }

    private void DrawCenteredText(string text, int y, Color32 color, int scale = 1)
    {
        int width = MeasureTextWidth(text, scale);
        int x = (ScreenWidth - width) / 2;
        DrawText(text, x, y, color, scale);
    }

    private int MeasureTextWidth(string text, int scale = 1)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }
        return (text.Length * 6 - 1) * scale;
    }

    private void DrawText(string text, int startX, int startY, Color32 color, int scale = 1)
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
