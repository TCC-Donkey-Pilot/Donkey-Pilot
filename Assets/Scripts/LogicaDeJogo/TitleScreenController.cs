using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Lógica de Jogo: controla a navegação da tela de título (RF03),
// permitindo ir direto para a partida (JOGAR) ou abrir a tela de instruções (TUTORIAL)
// via arcade stick/teclado (Cima/Baixo + Pulo/Enter) ou clique do mouse.
public class TitleScreenController : MonoBehaviour
{
    public const int OptionPlay = 0;
    public const int OptionTutorial = 1;

    [Header("Referências")]
    public TitleScreenView view;

    [Header("Navegação")]
    [Tooltip("Nome da cena carregada ao escolher JOGAR (passa pela LoadingScene antes da MainScene)")]
    public string gameplaySceneName = "LoadingScene";
    [Tooltip("Nome da cena de instruções carregada ao escolher TUTORIAL")]
    public string tutorialSceneName = "InstructionsScene";

    private int selectedIndex = OptionPlay;
    private bool verticalAxisHeld;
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
    }

    private void Update()
    {
        if (isLoadingScene)
        {
            return;
        }

        HandleKeyboardAndStickNavigation();

        int hovered = -1;
        if (view != null && Camera.main != null)
        {
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            hovered = view.GetOptionAtWorldPoint(mouseWorld);
            if (hovered >= 0)
            {
                selectedIndex = hovered;
            }
            view.SetSelectionState(selectedIndex, hovered);
        }

        bool clickedOption = hovered >= 0 && Input.GetMouseButtonDown(0);
        bool pressedConfirm = Input.GetButtonDown("Jump") ||
                              Input.GetKeyDown(KeyCode.Return) ||
                              Input.GetKeyDown(KeyCode.KeypadEnter);

        if (clickedOption)
        {
            ActivateOption(hovered);
        }
        else if (pressedConfirm)
        {
            ActivateOption(selectedIndex);
        }
    }

    private void HandleKeyboardAndStickNavigation()
    {
        float vertical = Input.GetAxisRaw("Vertical");
        bool pressedUp = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
        bool pressedDown = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);

        if (pressedUp)
        {
            selectedIndex = OptionPlay;
            verticalAxisHeld = true;
            return;
        }

        if (pressedDown)
        {
            selectedIndex = OptionTutorial;
            verticalAxisHeld = true;
            return;
        }

        if (Mathf.Abs(vertical) > 0.5f)
        {
            if (!verticalAxisHeld)
            {
                selectedIndex = vertical > 0f ? OptionPlay : OptionTutorial;
                verticalAxisHeld = true;
            }
        }
        else
        {
            verticalAxisHeld = false;
        }
    }

    private void ActivateOption(int optionIndex)
    {
        if (optionIndex == OptionTutorial)
        {
            OpenTutorial();
        }
        else
        {
            StartGame();
        }
    }

    public void StartGame()
    {
        LoadTargetScene(gameplaySceneName);
    }

    public void OpenTutorial()
    {
        LoadTargetScene(tutorialSceneName);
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
