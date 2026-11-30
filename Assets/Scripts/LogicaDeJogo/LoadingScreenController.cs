using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Lógica de Jogo: controla a duração da tela de loading (RF01) exibida
// após o jogador escolher JOGAR (no menu inicial ou no tutorial), atualizando o
// progresso visual e avançando automaticamente para a MainScene ao completar o carregamento.
public class LoadingScreenController : MonoBehaviour
{
    [Header("Referências")]
    public LoadingScreenView view;

    [Header("Navegação")]
    [Tooltip("Nome da cena carregada ao finalizar o loading")]
    public string nextSceneName = "MainScene";

    [Header("Temporização")]
    [Tooltip("Duração total da tela de loading em segundos")]
    public float loadingDuration = 4f;

    private float elapsed;
    private bool isLoadingNextScene;

    private void Awake()
    {
        if (view == null)
        {
            view = GetComponent<LoadingScreenView>();
        }
    }

    private void Start()
    {
        elapsed = 0f;
        view?.SetLoadingState(0f);
    }

    private void Update()
    {
        if (isLoadingNextScene)
        {
            return;
        }

        elapsed += Time.deltaTime;
        float duration = Mathf.Max(0.2f, loadingDuration);
        float progress = Mathf.Clamp01(elapsed / duration);

        view?.SetLoadingState(progress);

        if (elapsed >= duration)
        {
            ProceedToNextScene();
        }
    }

    public void ProceedToNextScene()
    {
        if (isLoadingNextScene || string.IsNullOrEmpty(nextSceneName))
        {
            return;
        }

        isLoadingNextScene = true;
        SceneManager.LoadScene(nextSceneName);
    }
}
