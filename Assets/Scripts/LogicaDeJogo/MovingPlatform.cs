using UnityEngine;

// Marca uma plataforma que se move (hoje, só as do Elevator.cs) e expõe a velocidade dela
// naquele passo de física. O Player.cs lê isso pra carregar o Mario junto enquanto ele está
// em pé em cima: sem isso, numa plataforma descendo, o Mario descola dela a cada passo, perde
// o "grounded" e acaba atravessando a plataforma — o esquema de plataforma "só por cima" feito
// em código no Player.cs ignora a colisão justamente enquanto ele não está no chão.
public class MovingPlatform : MonoBehaviour
{
    public Vector2 Velocity { get; set; }
}
