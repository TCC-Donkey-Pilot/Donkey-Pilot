using UnityEngine;

// Marca uma escada (LadderGrid) como quebrada. Não muda nada na escada em si: só avisa o
// Player.cs e o Fireball.cs para ignorá-la, então nem o Tico nem o foguinho sobem ou
// descem por ela.
//
// Os barris continuam descendo normalmente, porque eles reconhecem a escada pela layer
// "Ladder" (Barrel.cs), sem olhar este componente.
[DisallowMultipleComponent]
[RequireComponent(typeof(LadderGrid))]
public class BrokenLadder : MonoBehaviour
{
}
