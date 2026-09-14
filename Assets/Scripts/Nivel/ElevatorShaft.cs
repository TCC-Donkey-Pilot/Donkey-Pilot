using System.Collections.Generic;
using UnityEngine;

// Monta a parte VISUAL do poço do elevador — motor no topo, o mesmo motor espelhado na base
// e a "corda" entre os dois — e informa onde começa e onde termina o percurso das plataformas.
// Não move nada e não conhece o Mario: quem faz as plataformas descerem, resetarem e esmagarem
// é o Elevator.cs (Lógica de Jogo), que fica no mesmo GameObject e lê TravelTopY/TravelBottomY.
//
// As peças visuais são geradas como filhos marcados com HideFlags.DontSave: são recriadas
// sempre que a cena carrega ou algum valor do Inspector muda, e nunca são gravadas na cena.
// É assim porque não existe sprite de corda no dk_sprites.png — ela é um sprite criado em
// código, e um sprite criado em código não pode ser salvo dentro da cena.
//
// Os motores têm collider sólido (layer Ground + SolidGround): o Mario pode subir neles e se
// chocar com eles. A corda não tem collider nenhum, então não interfere no Mario nem nos barris.
[ExecuteAlways]
public class ElevatorShaft : MonoBehaviour
{
    private const string GeneratedPrefix = "[Elevador] "; // identifica os filhos gerados, pra poder apagá-los antes de gerar de novo

    [Header("Tamanho do poço")]
    [Tooltip("Altura total, do topo do motor de cima até a base do motor de baixo")]
    public float height = 6f;
    public int pixelsPerUnit = 16;

    [Header("Motores (topo e base)")]
    [Tooltip("Sprite do motor/polia (dk_sprites_104). O motor de baixo usa o mesmo sprite espelhado na vertical")]
    public Sprite motorSprite;

    [Header("Corda (só visual, sem collider)")]
    public int ropeWidthPixels = 2;
    public Color ropeColor = new Color(0.25f, 0.25f, 0.25f, 1f);

    [Header("Renderização")]
    [Tooltip("Sorting Order dos motores — a corda fica uma camada atrás, pra passar por trás das plataformas")]
    public int sortingOrder = -1;

    private static Sprite ropeSprite; // compartilhado entre todos os elevadores; criado uma vez só

    private readonly List<Collider2D> motorColliders = new List<Collider2D>();

    // Lido pelo Elevator.cs: o Mario só é esmagado se estiver em pé em cima de um destes.
    public IReadOnlyList<Collider2D> MotorColliders => motorColliders;

    private float PixelSize => 1f / pixelsPerUnit;
    private float SnappedHeight => Mathf.Round(height / PixelSize) * PixelSize;
    private float MotorHeight => motorSprite != null ? motorSprite.bounds.size.y : 1f;

    // Limites do percurso das plataformas: da base do motor de cima até o topo do motor de baixo.
    // O Elevator.cs reseta a plataforma quando a base dela chega em TravelBottomY.
    public float TravelTopY => transform.position.y + SnappedHeight / 2f - MotorHeight;
    public float TravelBottomY => transform.position.y - SnappedHeight / 2f + MotorHeight;

    private void Awake()
    {
        Build();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Mesmo cuidado do LadderGrid.cs: criar/apagar objetos dentro do OnValidate gera avisos,
        // então a geração fica pra logo depois.
        UnityEditor.EditorApplication.delayCall -= Build;
        UnityEditor.EditorApplication.delayCall += Build;
    }

    private void OnDestroy()
    {
        UnityEditor.EditorApplication.delayCall -= Build;
    }
#endif

    public void Build()
    {
        // "this == null" cobre o delayCall chegando depois do objeto já ter sido destruído.
        // A cena inválida cobre o próprio arquivo Elevator.prefab (asset): o Unity não deixa
        // criar filhos dentro de um prefab asset, só nas instâncias dele que estão em cena.
        if (this == null || !gameObject.scene.IsValid())
        {
            return;
        }

        // Alinha o poço à grade de pixels, igual o LadderGrid.cs faz com as escadas
        Vector3 position = transform.position;
        position.x = Mathf.Round(position.x / PixelSize) * PixelSize;
        position.y = Mathf.Round(position.y / PixelSize) * PixelSize;
        transform.position = position;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        ClearGenerated();

        float halfHeight = SnappedHeight / 2f;
        float motorHeight = MotorHeight;

        if (motorSprite != null)
        {
            AddMotorCollider(CreatePiece("Motor Topo", motorSprite, halfHeight - motorHeight / 2f, false, sortingOrder, Color.white));
            AddMotorCollider(CreatePiece("Motor Base", motorSprite, -halfHeight + motorHeight / 2f, true, sortingOrder, Color.white));
        }

        float ropeLength = SnappedHeight - 2f * motorHeight;
        if (ropeLength > 0f)
        {
            SpriteRenderer rope = CreatePiece("Corda", GetRopeSprite(), 0f, false, sortingOrder - 1, ropeColor);
            rope.transform.localScale = new Vector3(ropeWidthPixels * PixelSize, ropeLength, 1f);
        }
    }

    // Collider do tamanho do sprite, no layer Ground (o raycast de chão do Player.cs e do
    // Barrel.cs só enxerga esse layer) e marcado como SolidGround pra não virar "só por cima".
    private void AddMotorCollider(SpriteRenderer motor)
    {
        GameObject piece = motor.gameObject;
        piece.layer = LayerMask.NameToLayer("Ground");

        Bounds spriteBounds = motor.sprite.bounds;
        BoxCollider2D box = piece.AddComponent<BoxCollider2D>();
        box.size = spriteBounds.size;
        box.offset = new Vector2(spriteBounds.center.x, spriteBounds.center.y * (motor.flipY ? -1f : 1f));

        piece.AddComponent<SolidGround>();
        motorColliders.Add(box);
    }

    private void ClearGenerated()
    {
        motorColliders.Clear();

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (!child.name.StartsWith(GeneratedPrefix))
            {
                continue;
            }

            if (Application.isPlaying)
            {
                child.SetActive(false); // Destroy só age no fim do frame — some da tela já agora
                Destroy(child);
            }
            else
            {
                DestroyImmediate(child);
            }
        }
    }

    private SpriteRenderer CreatePiece(string pieceName, Sprite sprite, float centerLocalY, bool flipY, int order, Color color)
    {
        GameObject piece = new GameObject(GeneratedPrefix + pieceName);
        piece.hideFlags = HideFlags.DontSave;
        piece.transform.SetParent(transform, false);

        // Compensa um pivot que não esteja no centro do sprite (espelhado, o deslocamento inverte)
        float pivotOffset = sprite.bounds.center.y * (flipY ? -1f : 1f);
        piece.transform.localPosition = new Vector3(0f, centerLocalY - pivotOffset, 0f);

        SpriteRenderer spriteRenderer = piece.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.flipY = flipY;
        spriteRenderer.color = color;
        spriteRenderer.sortingOrder = order;
        return spriteRenderer;
    }

    // Sprite de 1x1 unidade totalmente branco: a cor vem do SpriteRenderer (ropeColor) e o
    // tamanho vem da escala do objeto (largura em pixels x comprimento do percurso).
    private static Sprite GetRopeSprite()
    {
        if (ropeSprite != null)
        {
            return ropeSprite;
        }

        Texture2D texture = new Texture2D(1, 1)
        {
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();

        ropeSprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        ropeSprite.hideFlags = HideFlags.HideAndDontSave;
        return ropeSprite;
    }

    // Mostra no Scene View o trecho em que as plataformas andam (linha amarela)
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0f, 0.8f);
        float x = transform.position.x;
        Gizmos.DrawLine(new Vector3(x - 0.5f, TravelTopY), new Vector3(x + 0.5f, TravelTopY));
        Gizmos.DrawLine(new Vector3(x - 0.5f, TravelBottomY), new Vector3(x + 0.5f, TravelBottomY));
        Gizmos.DrawLine(new Vector3(x, TravelTopY), new Vector3(x, TravelBottomY));
    }
}
