using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Camada de Apresentação: mantém a janela do jogo sempre no monitor externo (o monitor em
// pé, 4:5, da moldura do barco), mesmo com o notebook configurado como tela principal do
// Windows. Não precisa ser colocado em nenhuma cena: é criado sozinho quando o jogo abre
// (RuntimeInitializeOnLoadMethod) e sobrevive às trocas de cena (DontDestroyOnLoad).
//
// Qual tela é escolhida, em ordem de prioridade:
//   1. Argumento de linha de comando "-tela N" (N começa em 1, na ordem que aparece no
//      Player.log ao abrir o jogo). Ex.: atalho para  "Donkey Pilot.exe" -tela 2
//   2. A primeira tela em retrato (altura maior que a largura), já que o jogo é 4:5 em pé.
//   3. Se nenhuma das anteriores existir, não mexe na janela.
//
// Além de mover ao abrir, confere de novo a cada cena carregada e a cada
// intervaloVerificacao segundos, trazendo a janela de volta se algo a levar para outra tela.
//
// Só age na build. No Editor a Game view é uma janela do próprio Editor: basta arrastá-la
// para o monitor desejado.
public class GameDisplayKeeper : MonoBehaviour
{
    private const float intervaloVerificacao = 1f;
    private const string argumentoTela = "-tela";

    private readonly List<DisplayInfo> telas = new List<DisplayInfo>();
    private int telaPedidaNaLinhaDeComando;   // 0 = não informada
    private bool movendo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CriarAoIniciar()
    {
#if !UNITY_EDITOR
        var objeto = new GameObject(nameof(GameDisplayKeeper));
        DontDestroyOnLoad(objeto);
        objeto.AddComponent<GameDisplayKeeper>();
#endif
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
    }

    private IEnumerator Start()
    {
        telaPedidaNaLinhaDeComando = LerTelaDaLinhaDeComando();

        // Registra as telas no Player.log, com a numeração usada pelo "-tela N".
        Screen.GetDisplayLayout(telas);
        for (int i = 0; i < telas.Count; i++)
        {
            Debug.Log($"[GameDisplayKeeper] Tela {i + 1}: '{telas[i].name}' {telas[i].width}x{telas[i].height}");
        }

        var espera = new WaitForSecondsRealtime(intervaloVerificacao);
        while (true)
        {
            GarantirTelaCerta();
            yield return espera;
        }
    }

    private void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        GarantirTelaCerta();
    }

    private void GarantirTelaCerta()
    {
        if (movendo)
        {
            return;
        }

        Screen.GetDisplayLayout(telas);
        if (!TentarEscolherTela(out DisplayInfo alvo))
        {
            return;
        }

        if (MesmaTela(Screen.mainWindowDisplayInfo, alvo))
        {
            return;
        }

        StartCoroutine(MoverPara(alvo));
    }

    private IEnumerator MoverPara(DisplayInfo alvo)
    {
        movendo = true;
        Debug.Log($"[GameDisplayKeeper] Movendo a janela para '{alvo.name}' ({alvo.width}x{alvo.height}).");

        yield return Screen.MoveMainWindowTo(alvo, Vector2Int.zero);
        yield return null; // Screen.width/height só refletem a tela nova no frame seguinte

        // Em tela cheia, garante a resolução da tela nova (senão pode ficar com a do notebook).
        if (Screen.fullScreenMode != FullScreenMode.Windowed &&
            (Screen.width != alvo.width || Screen.height != alvo.height))
        {
            Screen.SetResolution(alvo.width, alvo.height, Screen.fullScreenMode);
        }

        movendo = false;
    }

    private bool TentarEscolherTela(out DisplayInfo alvo)
    {
        alvo = default;

        if (telas.Count < 2)
        {
            return false; // só uma tela ligada: não há para onde mover
        }

        if (telaPedidaNaLinhaDeComando >= 1 && telaPedidaNaLinhaDeComando <= telas.Count)
        {
            alvo = telas[telaPedidaNaLinhaDeComando - 1];
            return true;
        }

        foreach (DisplayInfo tela in telas)
        {
            if (tela.height > tela.width)
            {
                alvo = tela;
                return true;
            }
        }

        return false;
    }

    private static bool MesmaTela(DisplayInfo a, DisplayInfo b)
    {
        return a.name == b.name && a.width == b.width && a.height == b.height;
    }

    private static int LerTelaDaLinhaDeComando()
    {
        string[] argumentos = Environment.GetCommandLineArgs();
        for (int i = 0; i < argumentos.Length - 1; i++)
        {
            if (string.Equals(argumentos[i], argumentoTela, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(argumentos[i + 1], out int numero))
            {
                return numero;
            }
        }
        return 0;
    }
}
