using UnityEngine;

// Permite forçar manualmente a direção de rolagem dos barris numa plataforma específica,
// independente da rotação exata do objeto.
//
// Motivo: antes, as plataformas eram geradas automaticamente pelo PlatformGrid.cs, sempre
// com uma inclinação real e consistente, então dava pra descobrir a direção certa só olhando
// o sinal de transform.right.y. Agora que as plataformas são instâncias manuais do
// Platform.prefab, encaixadas nos espaços do background do professor, algumas têm uma
// rotação pequena aplicada só por ajuste visual (pra encaixar no sprite de fundo), que não
// necessariamente indica a direção real de rolagem esperada ali — daí o barril às vezes ir
// pro lado errado em certas plataformas.
//
// Deixe em "Auto" (padrão) pra manter o cálculo automático pela rotação. Se um barril estiver
// rolando pro lado errado numa plataforma específica, adicione este componente a ela (Add
// Component > Platform Roll Direction) e force manualmente para Left ou Right.
public enum RollDirectionOverride
{
    Auto,
    Left,
    Right
}

public class PlatformRollDirection : MonoBehaviour
{
    public RollDirectionOverride direction = RollDirectionOverride.Auto;
}
