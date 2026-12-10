using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Lógica de Jogo: controla a navegação da tela de instruções/tutorial (RF05),
// permitindo voltar para a TitleScene (VOLTAR / Esc) ou iniciar diretamente a MainScene (JOGAR).
public class InstructionsScreenController : MonoBehaviour
{
    public const int OptionBack = 0;
    public const int OptionPlay = 1;

    [Header("Referências")]
    public InstructionsScreenView view;

    [Header("Navegação")]
    public string titleSceneName = "TitleScene";
    public string gameplaySceneName = "LoadingScene";

    private int selectedIndex = OptionPlay; // JOGAR já vem selecionado por padrão
    private bool horizontalAxisHeld;
    private bool isLoadingScene;

    private void Awake()
    {
        if (view == null)
        {
            view = GetComponent<InstructionsScreenView>();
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

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            GoBack();
            return;
        }

        int previousSelected = selectedIndex;
        HandleHorizontalNavigation();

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

    private void HandleHorizontalNavigation()
    {
        float horizontal = GameInput.GetAxis("Horizontal", raw: true);
        bool pressedLeft = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
        bool pressedRight = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);

        if (pressedLeft)
        {
            selectedIndex = OptionBack;
            horizontalAxisHeld = true;
            return;
        }

        if (pressedRight)
        {
            selectedIndex = OptionPlay;
            horizontalAxisHeld = true;
            return;
        }

        if (Mathf.Abs(horizontal) > 0.5f)
        {
            if (!horizontalAxisHeld)
            {
                selectedIndex = horizontal < 0f ? OptionBack : OptionPlay;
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

        if (optionIndex == OptionBack)
        {
            GoBack();
        }
        else
        {
            StartGame();
        }
    }

    public void GoBack()
    {
        LoadTargetScene(titleSceneName);
    }

    public void StartGame()
    {
        LoadTargetScene(gameplaySceneName);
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
