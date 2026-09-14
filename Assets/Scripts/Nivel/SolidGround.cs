using UnityEngine;

// Marcador pra um collider do layer "Ground" que deve ser sólido por TODOS os lados, e não
// "só por cima" como as plataformas. O Player.cs normalmente ignora a colisão com tudo que é
// Ground enquanto o Mario está no ar (pra ele atravessar plataformas por baixo); colliders com
// este componente ficam de fora dessa regra — o Mario pisa em cima, bate a cabeça por baixo
// e se choca pelas laterais.
//
// Hoje é usado nos motores do elevador (ElevatorShaft.cs) e nas plataformas do elevador, que o
// Elevator.cs marca ao criar (as plataformas normais da fase continuam "só por cima").
public class SolidGround : MonoBehaviour
{
}
