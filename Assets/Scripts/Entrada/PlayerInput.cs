using UnityEngine;

// Camada de Entrada: única responsabilidade é ler o input do jogador a cada frame e
// expor isso como dados simples. Não sabe nada sobre física, animação ou regras do jogo —
// por isso o Player.cs (e futuramente qualquer outro sistema que precise de input) só
// depende desses valores, nunca de Input.GetAxis/GetButtonDown diretamente.
//
// Pensado desde já pro multiplayer (Fase de refatoração seguinte): o segundo jogador vai
// usar outra instância deste componente, configurada com os nomes de eixo do segundo
// jogador no Input Manager (ex: "Horizontal2", "Vertical2", "Jump2"), sem duplicar nada
// da lógica de movimento do Player.cs.
public class PlayerInput : MonoBehaviour
{
    [Header("Nomes dos eixos/botão (Project Settings > Input Manager)")]
    public string horizontalAxis = "Horizontal";
    public string verticalAxis = "Vertical";
    public string jumpButton = "Jump";
    public KeyCode restartKey = KeyCode.R;

    [Header("Controle do arcade (Raspberry Pi Pico RP2040)")]
    [Tooltip("Lê também o manche e o botão do controle USB (ver GameInput). Desligue numa instância de segundo jogador pra ela não reagir ao mesmo controle")]
    public bool readArcadeController = true;

    public float Horizontal { get; private set; }
    public float Vertical { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool RestartPressed { get; private set; }

    private void Update()
    {
        Horizontal = GameInput.GetAxis(horizontalAxis, raw: false, includeController: readArcadeController && horizontalAxis == "Horizontal");
        Vertical = GameInput.GetAxis(verticalAxis, raw: false, includeController: readArcadeController && verticalAxis == "Vertical");
        JumpPressed = GameInput.GetJumpDown(jumpButton, includeController: readArcadeController);
        RestartPressed = Input.GetKeyDown(restartKey);
    }
}
