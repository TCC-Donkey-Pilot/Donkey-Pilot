using UnityEngine;

// Marca uma escada (LadderGrid) como quebrada. Não muda nada na escada em si: só avisa o
// Player.cs que, se uma ponta dessa escada terminar no ar (sem plataforma), o Tico deve
// parar ali em vez de sair da escada e cair.
//
// Funciona nos dois pedaços de uma escada quebrada:
// - Pedaço de baixo (sai do chão e termina no ar): subindo, o Tico para quando a cabeça
//   chega no topo da escada.
// - Pedaço de cima (sai da plataforma de cima e termina no ar): descendo, o Tico para
//   quando os pés chegam na base da escada.
// A ponta que encosta numa plataforma continua funcionando igual a uma escada normal.
[DisallowMultipleComponent]
[RequireComponent(typeof(LadderGrid))]
public class BrokenLadder : MonoBehaviour
{
    [Tooltip("Ajuste fino de onde o Tico para ao subir, em unidades (1px = 0.0625). 0 = cabeça rente ao topo da escada; positivo deixa a cabeça passar do topo, negativo para antes")]
    public float margemTopo = 0f;
}
