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
// Roda ANTES de qualquer outro script (Player.cs, PlayerHealth.cs, etc.) nesse mesmo frame.
// Sem isso, a ordem de execução entre componentes do Unity não é garantida — se o Player.cs
// rodasse primeiro, ele leria o JumpPressed ainda com o valor do frame anterior (esse método
// só atualiza a propriedade aqui embaixo), perdendo o toque real do botão. Na prática isso se
// via como precisar apertar espaço duas vezes pra pular: a primeira leitura vinha atrasada um
// frame e "sumia", só a segunda pegava o valor certo.
[DefaultExecutionOrder(-100)]
public class PlayerInput : MonoBehaviour
{
    [Header("Nomes dos eixos/botão (Project Settings > Input Manager)")]
    public string horizontalAxis = "Horizontal";
    public string verticalAxis = "Vertical";
    public string jumpButton = "Jump";

    public float Horizontal { get; private set; }
    public float Vertical { get; private set; }
    public bool JumpPressed { get; private set; }

    private void Update()
    {
        Horizontal = Input.GetAxis(horizontalAxis);
        Vertical = Input.GetAxis(verticalAxis);
        JumpPressed = Input.GetButtonDown(jumpButton);
    }
}
