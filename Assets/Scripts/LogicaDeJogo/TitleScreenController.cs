using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Lógica de Jogo: controla o fluxo da tela de título (RF03),
// iniciando a cena principal quando o jogador clica em "JOGAR" ou aciona Pulo/Enter.
public class TitleScreenController : MonoBehaviour
{
    [Header("Referências")]
    public TitleScreenView view;

    [Header("Navegação")]
    [Tooltip("Nome da cena de gameplay carregada ao clicar em JOGAR")]
    public string gameplaySceneName = "MainScene";

    private bool isLoadingScene;

    private void Awake()
    {
        if (view == null)
        {
            view = GetComponent<TitleScreenView>();
        }
    }

    private void Update()
    {
        if (isLoadingScene)
        {
            return;
        }

        bool hovered = false;
        if (view != null && Camera.main != null)
        {
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            hovered = view.ContainsPlayButtonWorldPoint(mouseWorld);
            view.SetPlayButtonHovered(hovered);
        }

        bool clickedPlayButton = hovered && Input.GetMouseButtonDown(0);
        bool pressedStartKey = Input.GetButtonDown("Jump") ||
                               Input.GetKeyDown(KeyCode.Return) ||
                               Input.GetKeyDown(KeyCode.KeypadEnter);

        if (clickedPlayButton || pressedStartKey)
        {
            StartGame();
        }
    }

    public void StartGame()
    {
        if (isLoadingScene)
        {
            return;
        }

        isLoadingScene = true;
        SceneManager.LoadScene(gameplaySceneName);
    }
}
