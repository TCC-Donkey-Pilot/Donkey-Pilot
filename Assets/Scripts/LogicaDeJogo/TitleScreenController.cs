using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Lógica de Jogo: controla a navegação da tela de título (RF03),
// permitindo iniciar a partida (JOGAR), abrir o tutorial (TUTORIAL) ou fechar
// o jogo (SAIR, com confirmação opcional) via arcade stick/teclado ou mouse.
public class TitleScreenController : MonoBehaviour
{
    public const int OptionPlay = 0;
    public const int OptionTutorial = 1;
    public const int OptionExit = 2;
    private const int OptionCount = 3;

    public const int ConfirmNo = 0;
    public const int ConfirmYes = 1;

    [Header("Referências")]
    public TitleScreenView view;

    [Header("Navegação")]
    [Tooltip("Nome da cena carregada ao escolher JOGAR (passa pela LoadingScene antes da MainScene)")]
    public string gameplaySceneName = "LoadingScene";
    [Tooltip("Nome da cena de instruções carregada ao escolher TUTORIAL")]
    public string tutorialSceneName = "InstructionsScene";

    [Header("Confirmação de Saída")]
    [Tooltip("Se ativado, exibe modal de confirmação antes de encerrar o aplicativo")]
    public bool requireExitConfirmation = true;

    private int selectedIndex = OptionPlay;
    private bool verticalAxisHeld;
    private bool horizontalAxisHeld;
    private bool isConfirmingExit;
    private int confirmSelectedIndex = ConfirmNo;
    private bool isLoadingScene;

    private void Awake()
    {
        if (view == null)
        {
            view = GetComponent<TitleScreenView>();
        }
    }

    private void Start()
    {
        view?.SetSelectionState(selectedIndex, -1);
        view?.SetExitConfirmationState(false, confirmSelectedIndex, -1);
    }

    private void Update()
    {
        if (isLoadingScene)
        {
            return;
        }

        if (isConfirmingExit)
        {
            UpdateExitConfirmation();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            RequestExit();
            return;
        }

        int previousSelected = selectedIndex;
        HandleKeyboardAndStickNavigation();

        int hovered = -1;
        if (view != null && Camera.main != null)
        {
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(CRTFilter.ScreenToGameCamera(Input.mousePosition));
            hovered = view.GetOptionAtWorldPoint(mouseWorld);
            if (hovered >= 0)
            {
                selectedIndex = hovered;
            }
            view.SetSelectionState(selectedIndex, hovered);
        }

        if (selectedIndex != previousSelected)
        {
            AudioManager.Instance?.PlayMenuNavigate();
        }

        bool clickedOption = hovered >= 0 && Input.GetMouseButtonDown(0);
        bool pressedConfirm = GameInput.GetJumpDown() ||
                              Input.GetKeyDown(KeyCode.Return) ||
                              Input.GetKeyDown(KeyCode.KeypadEnter) ||
                              Input.GetKeyDown(KeyCode.Space);

        if (clickedOption)
        {
            ActivateOption(hovered);
        }
        else if (pressedConfirm)
        {
            ActivateOption(selectedIndex);
        }
    }

    private void UpdateExitConfirmation()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseExitConfirmation();
            return;
        }

        int previousConfirmSelected = confirmSelectedIndex;
        HandleConfirmationNavigation();

        int hovered = -1;
        if (view != null && Camera.main != null)
        {
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(CRTFilter.ScreenToGameCamera(Input.mousePosition));
            hovered = view.GetConfirmOptionAtWorldPoint(mouseWorld);
            if (hovered >= 0)
            {
                confirmSelectedIndex = hovered;
            }
            view.SetExitConfirmationState(true, confirmSelectedIndex, hovered);
        }

        if (confirmSelectedIndex != previousConfirmSelected)
        {
            AudioManager.Instance?.PlayMenuNavigate();
        }

        bool clickedOption = hovered >= 0 && Input.GetMouseButtonDown(0);
        bool pressedConfirm = GameInput.GetJumpDown() ||
                              Input.GetKeyDown(KeyCode.Return) ||
                              Input.GetKeyDown(KeyCode.KeypadEnter) ||
                              Input.GetKeyDown(KeyCode.Space);

        if (clickedOption)
        {
            ActivateConfirmOption(hovered);
        }
        else if (pressedConfirm)
        {
            ActivateConfirmOption(confirmSelectedIndex);
        }
    }

    private void HandleKeyboardAndStickNavigation()
    {
        float vertical = GameInput.GetAxis("Vertical", raw: true);
        bool pressedUp = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
        bool pressedDown = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);

        if (pressedUp)
        {
            selectedIndex = Mathf.Max(0, selectedIndex - 1);
            verticalAxisHeld = true;
            return;
        }

        if (pressedDown)
        {
            selectedIndex = Mathf.Min(OptionCount - 1, selectedIndex + 1);
            verticalAxisHeld = true;
            return;
        }

        if (Mathf.Abs(vertical) > 0.5f)
        {
            if (!verticalAxisHeld)
            {
                int delta = vertical > 0f ? -1 : 1;
                selectedIndex = Mathf.Clamp(selectedIndex + delta, 0, OptionCount - 1);
                verticalAxisHeld = true;
            }
        }
        else
        {
            verticalAxisHeld = false;
        }
    }

    private void HandleConfirmationNavigation()
    {
        float horizontal = GameInput.GetAxis("Horizontal", raw: true);
        bool pressedLeft = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
        bool pressedRight = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);

        if (pressedLeft)
        {
            confirmSelectedIndex = ConfirmNo;
            horizontalAxisHeld = true;
            return;
        }

        if (pressedRight)
        {
            confirmSelectedIndex = ConfirmYes;
            horizontalAxisHeld = true;
            return;
        }

        if (Mathf.Abs(horizontal) > 0.5f)
        {
            if (!horizontalAxisHeld)
            {
                confirmSelectedIndex = horizontal < 0f ? ConfirmNo : ConfirmYes;
                horizontalAxisHeld = true;
            }
        }
        else
        {
            horizontalAxisHeld = false;
        }
    }

    private void ActivateOption(int optionIndex)
    {
        AudioManager.Instance?.PlayMenuClick();

        if (optionIndex == OptionTutorial)
        {
            OpenTutorial();
        }
        else if (optionIndex == OptionExit)
        {
            RequestExit();
        }
        else
        {
            StartGame();
        }
    }

    private void ActivateConfirmOption(int confirmIndex)
    {
        AudioManager.Instance?.PlayMenuClick();

        if (confirmIndex == ConfirmYes)
        {
            QuitGame();
        }
        else
        {
            CloseExitConfirmation();
        }
    }

    public void RequestExit()
    {
        if (!requireExitConfirmation)
        {
            QuitGame();
            return;
        }

        isConfirmingExit = true;
        confirmSelectedIndex = ConfirmNo;
        horizontalAxisHeld = true;
        view?.SetExitConfirmationState(true, confirmSelectedIndex, -1);
    }

    public void CloseExitConfirmation()
    {
        isConfirmingExit = false;
        view?.SetExitConfirmationState(false, ConfirmNo, -1);
        view?.SetSelectionState(selectedIndex, -1);
    }

    public void StartGame()
    {
        LoadTargetScene(gameplaySceneName);
    }

    public void OpenTutorial()
    {
        LoadTargetScene(tutorialSceneName);
    }

    public void QuitGame()
    {
        if (isLoadingScene)
        {
            return;
        }

        isLoadingScene = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void LoadTargetScene(string sceneName)
    {
        if (isLoadingScene || string.IsNullOrEmpty(sceneName))
        {
            return;
        }

        isLoadingScene = true;
        SceneManager.LoadScene(sceneName);
    }
}
