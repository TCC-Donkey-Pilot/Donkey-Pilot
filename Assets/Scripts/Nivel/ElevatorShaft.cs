using System.Collections.Generic;
using UnityEngine;

// Monta a parte VISUAL do poço do elevador — motor no topo, o mesmo motor espelhado na base,
// a "corda" entre os dois e a máscara (SpriteMask) do vão livre — e informa onde começa e onde
// termina o percurso das plataformas.
//
// O Motor Topo recebe colisor sólido (Ground + SolidGround) para bloquear e prensar quem sobe.
// O Motor Base recebe um colisor Trigger: não bloqueia a passagem horizontal do Mario pela
// plataforma de baixo, mas delimita a zona onde uma plataforma descendo prensa o Mario contra o chão.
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
    [Tooltip("Sprite do cabo (cabo_elevador), repetido verticalmente (Tiled). Se vazio, usa um retângulo de cor sólida como antes")]
    public Sprite ropeTileSprite;
    public int ropeWidthPixels = 2;
    public Color ropeColor = new Color(0.25f, 0.25f, 0.25f, 1f);

    [Header("Renderização")]
    [Tooltip("Sorting Order dos motores — as plataformas ficam 1 ordem atrás e a corda 2 ordens atrás")]
    public int sortingOrder = 0;

    private static Sprite ropeSprite; // compartilhado entre todos os elevadores; criado uma vez só

    private readonly List<Collider2D> motorColliders = new List<Collider2D>();

    public IReadOnlyList<Collider2D> MotorColliders => motorColliders;
    public Collider2D TopMotorCollider { get; private set; }
    public Collider2D BottomMotorCollider { get; private set; }

    private float PixelSize => 1f / pixelsPerUnit;
    private float SnappedHeight => Mathf.Round(height / PixelSize) * PixelSize;
    private float MotorHeight => motorSprite != null ? motorSprite.bounds.size.y : 1f;

    // Limites do vão livre entre os motores: da base do motor de cima até o topo do motor de baixo.
    public float TravelTopY => transform.position.y + SnappedHeight / 2f - MotorHeight;
    public float TravelBottomY => transform.position.y - SnappedHeight / 2f + MotorHeight;

    private void Awake()
    {
        Build();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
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
            // No elevador que desce (ElevatorDirection.Down), o Motor Topo fica no nível da plataforma
            // superior: usamos Trigger (isSolid: false) para que barris e o Mario atravessem livremente
            // sem bater numa parede invisível no andar de cima.
            // No elevador que sobe, o Motor Topo fica no teto e serve de batente/bloqueio (isSolid: true).
            Elevator elevator = GetComponent<Elevator>();
            bool isTopSolid = elevator == null || elevator.direction == ElevatorDirection.Up;

            TopMotorCollider = AddMotorCollider(
                CreatePiece("Motor Topo", motorSprite, halfHeight - motorHeight / 2f, false, sortingOrder, Color.white),
                isTopSolid ? MotorColliderMode.Solid : MotorColliderMode.Trigger
            );

            // O Motor Base fica na plataforma inferior: usamos o mesmo esquema "só por cima" das
            // plataformas comuns (layer Ground, sem SolidGround) — o Mario pode ficar em pé nele
            // (em vez de cair direto quando não há nenhuma plataforma do elevador passando por lá
            // naquele instante), mas continua passando livremente por baixo/pelo lado sem bater
            // numa parede invisível, igual qualquer outra plataforma comum da fase.
            BottomMotorCollider = AddMotorCollider(
                CreatePiece("Motor Base", motorSprite, -halfHeight + motorHeight / 2f, true, sortingOrder, Color.white),
                MotorColliderMode.OneWayPlatform
            );
        }

        float ropeLength = SnappedHeight - 2f * motorHeight;
        if (ropeLength > 0f)
        {
            if (ropeTileSprite != null)
            {
                SpriteRenderer rope = CreatePiece("Corda", ropeTileSprite, 0f, false, sortingOrder - 2, Color.white);
                rope.drawMode = SpriteDrawMode.Tiled;
                rope.size = new Vector2(ropeTileSprite.bounds.size.x, ropeLength);
            }
            else
            {
                SpriteRenderer rope = CreatePiece("Corda", GetRopeSprite(), 0f, false, sortingOrder - 2, ropeColor);
                rope.transform.localScale = new Vector3(ropeWidthPixels * PixelSize, ropeLength, 1f);
            }

            // Máscara do vão entre os dois motores: faz com que as plataformas do elevador
            // apareçam e desapareçam gradualmente conforme saem/entram nos motores.
            CreateShaftMask(ropeLength);
        }
    }

    private void CreateShaftMask(float maskHeight)
    {
        GameObject maskObj = new GameObject(GeneratedPrefix + "Mascara");
        maskObj.hideFlags = HideFlags.DontSave;
        maskObj.transform.SetParent(transform, false);
        maskObj.transform.localPosition = Vector3.zero;
        maskObj.transform.localScale = new Vector3(4f, maskHeight, 1f);

        SpriteMask mask = maskObj.AddComponent<SpriteMask>();
        mask.sprite = GetRopeSprite();
    }

    // Solid: bloqueia por todos os lados (ex: Motor Topo do elevador que sobe, usado pra prensar).
    // OneWayPlatform: mesmo esquema das plataformas comuns — sólido só por cima quando o Mario
    // está em pé, ignorado de qualquer outro ângulo (Motor Base, pra ele poder ficar em pé nela).
    // Trigger: nunca bloqueia, só serve de referência de zona (ex: Motor Topo do elevador que desce).
    private enum MotorColliderMode { Solid, OneWayPlatform, Trigger }

    private Collider2D AddMotorCollider(SpriteRenderer motor, MotorColliderMode mode)
    {
        GameObject piece = motor.gameObject;

        Bounds spriteBounds = motor.sprite.bounds;
        BoxCollider2D box = piece.AddComponent<BoxCollider2D>();
        box.size = spriteBounds.size;
        box.offset = new Vector2(spriteBounds.center.x, spriteBounds.center.y * (motor.flipY ? -1f : 1f));

        switch (mode)
        {
            case MotorColliderMode.Solid:
                piece.layer = LayerMask.NameToLayer("Ground");
                box.isTrigger = false;
                piece.AddComponent<SolidGround>();
                break;
            case MotorColliderMode.OneWayPlatform:
                piece.layer = LayerMask.NameToLayer("Ground");
                box.isTrigger = false;
                break;
            case MotorColliderMode.Trigger:
                piece.layer = LayerMask.NameToLayer("Ignore Raycast");
                box.isTrigger = true;
                break;
        }

        motorColliders.Add(box);
        return box;
    }

    private void ClearGenerated()
    {
        motorColliders.Clear();
        TopMotorCollider = null;
        BottomMotorCollider = null;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (!child.name.StartsWith(GeneratedPrefix))
            {
                continue;
            }

            if (Application.isPlaying)
            {
                child.SetActive(false);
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

        float pivotOffset = sprite.bounds.center.y * (flipY ? -1f : 1f);
        piece.transform.localPosition = new Vector3(0f, centerLocalY - pivotOffset, 0f);

        SpriteRenderer spriteRenderer = piece.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.flipY = flipY;
        spriteRenderer.color = color;
        spriteRenderer.sortingOrder = order;
        return spriteRenderer;
    }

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

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.85f, 0f, 0.8f);
        float x = transform.position.x;
        Gizmos.DrawLine(new Vector3(x - 0.5f, TravelTopY), new Vector3(x + 0.5f, TravelTopY));
        Gizmos.DrawLine(new Vector3(x - 0.5f, TravelBottomY), new Vector3(x + 0.5f, TravelBottomY));
        Gizmos.DrawLine(new Vector3(x, TravelTopY), new Vector3(x, TravelBottomY));
    }
}
