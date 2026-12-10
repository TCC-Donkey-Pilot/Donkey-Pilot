using UnityEngine;
using UnityEngine.Rendering.Universal;

// Camada de Apresentação: filtro de TV de tubo (CRT) em todas as telas do jogo.
//
// Não precisa ser colocado em nenhuma cena: é criado sozinho quando o jogo abre
// (RuntimeInitializeOnLoadMethod) e sobrevive às trocas de cena (DontDestroyOnLoad), igual ao
// GameDisplayKeeper.
//
// Como funciona:
//   1. A câmera principal de cada cena (com o Pixel Perfect Camera) passa a desenhar numa
//      textura na resolução nativa do jogo (256x320 no monitor do barco). É exatamente a mesma
//      área que o Pixel Perfect Camera já mostrava, então nada muda de enquadramento.
//   2. Uma segunda câmera, só deste filtro, desenha essa textura na tela inteira com o shader
//      DonkeyPilot/CRTFilter, ampliada por um fator inteiro (zoom). Assim cada pixel do jogo
//      vira exatamente zoom x zoom pixels da tela, e as linhas de varredura e a máscara de
//      fósforo ficam alinhadas 1:1 com os pixels do jogo.
//
// Os ajustes (intensidade das linhas, glow, brilho, ligar/desligar...) ficam no material
// Assets/Resources/CRTFilter.mat e podem ser mexidos com o jogo rodando.
public class CRTFilter : MonoBehaviour
{
    private const string MaterialResourceName = "CRTFilter";

    // Lugar bem longe do cenário, onde só a câmera do filtro enxerga a "tela" dele
    private static readonly Vector3 PresenterOrigin = new Vector3(0f, -100000f, 0f);
    private static readonly Vector2Int DefaultReferenceResolution = new Vector2Int(256, 320);

    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int SourceSizeId = Shader.PropertyToID("_SourceSize");

    private static CRTFilter instance;

    private Material material;
    private Camera presenterCamera;
    private Transform screenQuad;
    private MeshRenderer screenRenderer;
    private MaterialPropertyBlock propertyBlock;

    private Camera gameCamera;
    private RenderTexture gameTexture;
    private Vector2Int lastScreenSize;
    private Vector2Int lastReferenceResolution;
    private int zoom = 1;
    private Vector2 screenOffset; // canto inferior esquerdo da imagem do jogo na tela, em pixels

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStart()
    {
        Material crtMaterial = Resources.Load<Material>(MaterialResourceName);
        if (crtMaterial == null)
        {
            Debug.LogWarning($"[CRTFilter] Material 'Resources/{MaterialResourceName}' não encontrado — jogo segue sem o filtro CRT.");
            return;
        }

        var filterObject = new GameObject(nameof(CRTFilter));
        DontDestroyOnLoad(filterObject);
        instance = filterObject.AddComponent<CRTFilter>();
        instance.material = crtMaterial;
        instance.BuildPresenter();
        instance.LateUpdate(); // já prepara tudo antes do primeiro frame ser desenhado
    }

    // Converte uma posição da tela (ex.: Input.mousePosition) para os pixels da câmera do
    // jogo, que agora desenha numa textura menor. Use antes de Camera.ScreenToWorldPoint.
    // Sem o filtro ativo, devolve a mesma posição.
    public static Vector3 ScreenToGameCamera(Vector3 screenPosition)
    {
        if (instance == null || instance.gameCamera == null || instance.gameTexture == null ||
            instance.gameCamera.targetTexture != instance.gameTexture)
        {
            return screenPosition;
        }

        return new Vector3(
            (screenPosition.x - instance.screenOffset.x) / instance.zoom,
            (screenPosition.y - instance.screenOffset.y) / instance.zoom,
            screenPosition.z);
    }

    private void BuildPresenter()
    {
        var cameraObject = new GameObject("CRTFilter_Camera");
        cameraObject.transform.SetParent(transform, false);
        cameraObject.transform.position = PresenterOrigin + new Vector3(0f, 0f, -10f);

        presenterCamera = cameraObject.AddComponent<Camera>();
        presenterCamera.orthographic = true;
        presenterCamera.clearFlags = CameraClearFlags.SolidColor;
        presenterCamera.backgroundColor = Color.black;
        presenterCamera.nearClipPlane = 0.1f;
        presenterCamera.farClipPlane = 20f;
        presenterCamera.depth = 100f; // desenha depois da câmera do jogo
        presenterCamera.useOcclusionCulling = false;
        presenterCamera.allowHDR = false;
        presenterCamera.allowMSAA = false;

        var quadObject = new GameObject("CRTFilter_Tela");
        quadObject.transform.SetParent(transform, false);
        quadObject.transform.position = PresenterOrigin;
        screenQuad = quadObject.transform;

        quadObject.AddComponent<MeshFilter>().sharedMesh = BuildQuadMesh();
        screenRenderer = quadObject.AddComponent<MeshRenderer>();
        screenRenderer.sharedMaterial = material;
        screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        screenRenderer.receiveShadows = false;

        propertyBlock = new MaterialPropertyBlock();
    }

    private static Mesh BuildQuadMesh()
    {
        var mesh = new Mesh { name = "CRTFilter_Quad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        return mesh;
    }

    // Roda antes de a cena ser desenhada em cada frame: pega a câmera da cena atual e
    // refaz a textura se o tamanho da tela mudou (troca de monitor, janela redimensionada...).
    private void LateUpdate()
    {
        Camera sceneCamera = Camera.main;
        if (sceneCamera == null || sceneCamera == presenterCamera)
        {
            return;
        }

        Vector2Int referenceResolution = ReadReferenceResolution(sceneCamera);
        var screenSize = new Vector2Int(Screen.width, Screen.height);

        if (gameTexture == null || screenSize != lastScreenSize || referenceResolution != lastReferenceResolution)
        {
            RebuildTexture(screenSize, referenceResolution);
        }

        if (sceneCamera != gameCamera || sceneCamera.targetTexture != gameTexture)
        {
            gameCamera = sceneCamera;
            gameCamera.targetTexture = gameTexture;
        }
    }

    private static Vector2Int ReadReferenceResolution(Camera sceneCamera)
    {
        PixelPerfectCamera pixelPerfect = sceneCamera.GetComponent<PixelPerfectCamera>();
        if (pixelPerfect != null && pixelPerfect.refResolutionX > 0 && pixelPerfect.refResolutionY > 0)
        {
            return new Vector2Int(pixelPerfect.refResolutionX, pixelPerfect.refResolutionY);
        }
        return DefaultReferenceResolution;
    }

    private void RebuildTexture(Vector2Int screenSize, Vector2Int referenceResolution)
    {
        lastScreenSize = screenSize;
        lastReferenceResolution = referenceResolution;

        // Mesmo cálculo do Pixel Perfect Camera (modo Upscale Render Texture): maior zoom
        // inteiro que cabe na tela, e a textura cobre a tela inteira dividida por esse zoom.
        zoom = Mathf.Max(1, Mathf.Min(screenSize.x / referenceResolution.x, screenSize.y / referenceResolution.y));
        int width = Mathf.Max(2, screenSize.x / zoom / 2 * 2);
        int height = Mathf.Max(2, screenSize.y / zoom / 2 * 2);

        if (zoom < 3)
        {
            Debug.LogWarning($"[CRTFilter] Tela de {screenSize.x}x{screenSize.y}: cada pixel do jogo ocupa só {zoom}x{zoom} pixels, " +
                "pouco pra desenhar as linhas de varredura (precisa de 3x ou mais). No Editor, deixe a Game view em 1024x1280 " +
                "(ou ao menos 768x960) com Scale 1x.");
        }

        RenderTexture oldTexture = gameTexture;

        var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
        {
            sRGB = true,
            msaaSamples = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        gameTexture = new RenderTexture(descriptor)
        {
            name = "CRTFilter_ImagemDoJogo",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        gameTexture.Create();

        if (gameCamera != null)
        {
            gameCamera.targetTexture = gameTexture;
        }

        if (oldTexture != null)
        {
            oldTexture.Release();
            Destroy(oldTexture);
        }

        // Câmera do filtro: 1 unidade = 1 pixel da tela
        presenterCamera.orthographicSize = screenSize.y * 0.5f;

        // Imagem do jogo ampliada pelo zoom e centralizada, com as bordas caindo exatamente
        // em pixels inteiros da tela
        int shownWidth = width * zoom;
        int shownHeight = height * zoom;
        screenOffset = new Vector2((screenSize.x - shownWidth) / 2, (screenSize.y - shownHeight) / 2);

        Vector2 quadCenter = screenOffset + new Vector2(shownWidth, shownHeight) * 0.5f - (Vector2)screenSize * 0.5f;
        screenQuad.position = PresenterOrigin + new Vector3(quadCenter.x, quadCenter.y, 0f);
        screenQuad.localScale = new Vector3(shownWidth, shownHeight, 1f);

        propertyBlock.SetTexture(MainTexId, gameTexture);
        propertyBlock.SetVector(SourceSizeId, new Vector4(width, height, 1f / width, 1f / height));
        screenRenderer.SetPropertyBlock(propertyBlock);
    }

    private void OnDestroy()
    {
        if (gameCamera != null && gameCamera.targetTexture == gameTexture)
        {
            gameCamera.targetTexture = null;
        }

        if (gameTexture != null)
        {
            gameTexture.Release();
            Destroy(gameTexture);
        }

        if (instance == this)
        {
            instance = null;
        }
    }
}
