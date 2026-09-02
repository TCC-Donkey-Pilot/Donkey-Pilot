using UnityEngine;

// Estado visual de escalada, calculado pelo Player.cs (Lógica de Jogo) a partir da posição
// real do Mario em relação à plataforma/escada. É diferente do "climbing" da física: aqui
// é só sobre qual pose faz sentido mostrar em cada instante — por exemplo, ao começar a
// DESCER o Mario ainda está, na prática, em pé em cima da plataforma por alguns frames, então
// a pose de escalada só deve aparecer quando ele já estiver visivelmente abaixo dela.
public enum ClimbVisualState
{
    None,               // sem pose de escalada — cai nos ramos normais (parado/correndo/pulando)
    OnLadderIdle,       // parado no MEIO da escada, suspenso nela, esperando o próximo comando
    RestingAtLadderEnd, // acabou de subir/descer e está em pé numa plataforma de verdade, alinhado com a escada — só dura até ele apertar pra algum lado ou reengatar a escada
    Climbing,           // ciclo normal de escalada (subindo, ou já visivelmente abaixo da plataforma ao descer)
    StartingClimbDown,  // primeiro trecho logo depois de ficar visível abaixo da plataforma, ao começar a descer
    FinishingClimbUp    // último trecho antes de terminar de subir e ficar em pé na plataforma
}

// Camada de Apresentação: única responsabilidade é decidir qual sprite mostrar,
// a partir de um "estado" simples que o Player.cs empurra a cada frame (via SetState).
// Não sabe nada sobre input, física ou regras do jogo — só sabe animar.
//
// A animação de choque com o barril (hitSprites) também mora aqui: quem decide QUANDO
// tocar essa animação é o PlayerHealth.cs (Lógica de Jogo), via BlinkHitFrame()/
// BlinkVisibilityOnly()/SetVisible() — este componente só executa, nunca decide.
public class PlayerAnimator : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;

    public Sprite jumpSprite;
    public Sprite[] runSprites;
    public Sprite[] climbingSprites;
    public Sprite idleSprite;
    public int spriteIndex;
    public int climbingSpriteIndex;

    [Header("Pose parado no MEIO da escada")]
    public Sprite ladderIdleSprite; // pose fixa mostrada enquanto o Mario está suspenso no meio da escada, parado, esperando o próximo comando; se não for atribuída, continua o ciclo normal de escalada

    [Header("Pose parado logo após terminar de subir/descer")]
    public Sprite ladderEndIdleSprite; // pose fixa mostrada assim que ele termina de subir ou descer e fica em pé na plataforma, alinhado com a escada — só dura até ele apertar pra algum lado ou reengatar a escada; se não for atribuída, usa o Idle Sprite normal

    [Header("Poses de início de descida")]
    public Sprite[] climbDownStartSprites; // sequência de poses mostrada logo que fica visível abaixo da plataforma, ao começar a descer; toca uma vez e segura no último quadro; se vazio, continua o ciclo normal de escalada
    private int climbDownStartSpriteIndex;

    [Header("Poses finais de subida")]
    public Sprite[] climbFinishSprites; // sequência de poses (ex.: 4 quadros) mostrada no último trecho antes de terminar de subir; toca uma vez e segura no último quadro; se vazio, continua o ciclo normal de escalada
    private int climbFinishSpriteIndex;

    [Header("Velocidade da animação de escalada")]
    public int climbAnimationSlowdown = 3; // a cada quantos ticks de animação (1/12s cada) avança um quadro nas poses de escalada — 1 = velocidade normal (igual ao resto), valores maiores deixam mais lento, tipo "pixel a pixel" do jogo original. Não afeta correr/pular/parado.
    private int climbFrameTick;

    [Header("Animação de choque com barril")]
    public Sprite[] hitSprites; // opcional — sem sprites atribuídos, só pisca sem trocar de sprite
    private int hitSpriteIndex;

    private ClimbVisualState climbVisual;
    private bool grounded;
    private float horizontalSpeed;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    private void OnDisable()
    {
        CancelInvoke();
    }

    // Chamado pelo Player.cs a cada frame (Update), depois que ele já decidiu a pose de
    // escalada (ClimbVisualState), se está no chão e qual a velocidade horizontal atual.
    public void SetState(ClimbVisualState climbVisual, bool grounded, float horizontalSpeed)
    {
        // Toda vez que ENTRA em algum estado de escalada vindo de fora dela (None), reinicia o
        // "metrônomo" que deixa a troca de quadros mais lenta — senão o primeiro quadro dessa
        // escalada poderia já nascer com um atraso residual da vez anterior.
        if (climbVisual != ClimbVisualState.None && this.climbVisual == ClimbVisualState.None)
        {
            climbFrameTick = 0;
        }

        // Toda vez que ENTRA em StartingClimbDown ou FinishingClimbUp (vindo de qualquer outro
        // estado), reinicia a sequência correspondente do zero — senão ela poderia começar no
        // meio se o Mario tivesse passado por esse estado antes (ex.: parou e voltou a mexer).
        if (climbVisual == ClimbVisualState.StartingClimbDown && this.climbVisual != ClimbVisualState.StartingClimbDown)
        {
            climbDownStartSpriteIndex = 0;
        }

        if (climbVisual == ClimbVisualState.FinishingClimbUp && this.climbVisual != ClimbVisualState.FinishingClimbUp)
        {
            climbFinishSpriteIndex = 0;
        }

        this.climbVisual = climbVisual;
        this.grounded = grounded;
        this.horizontalSpeed = horizontalSpeed;
    }

    // Usado pelo PlayerHealth.cs durante o congelamento do choque com o barril,
    // pra animação de choque não competir pelo sprite com a animação normal.
    public void PauseAnimation()
    {
        CancelInvoke(nameof(AnimateSprite));
    }

    public void ResumeAnimation()
    {
        InvokeRepeating(nameof(AnimateSprite), 1f / 12f, 1f / 12f);
    }

    // Alterna visibilidade e, se ficou visível, avança um frame da animação de choque
    // (se houver hitSprites atribuídos). Usado pelo PlayerHealth durante o congelamento.
    public void BlinkHitFrame()
    {
        spriteRenderer.enabled = !spriteRenderer.enabled;

        if (spriteRenderer.enabled && hitSprites != null && hitSprites.Length > 0)
        {
            spriteRenderer.sprite = hitSprites[hitSpriteIndex % hitSprites.Length];
            hitSpriteIndex++;
        }
    }

    // Só alterna visibilidade, sem trocar sprite — usado durante a invencibilidade
    // pós-reset (o Mario já volta a mostrar o sprite normal de movimento, só pisca).
    public void BlinkVisibilityOnly()
    {
        spriteRenderer.enabled = !spriteRenderer.enabled;
    }

    public void SetVisible(bool visible)
    {
        spriteRenderer.enabled = visible;
    }

    public void ResetHitFrame()
    {
        hitSpriteIndex = 0;
    }

    private void AnimateSprite()
    {
        bool isClimbVisual = climbVisual == ClimbVisualState.StartingClimbDown
            || climbVisual == ClimbVisualState.Climbing
            || climbVisual == ClimbVisualState.FinishingClimbUp;

        // As poses de escalada rodam nesse mesmo tick de 1/12s, mas só trocam de quadro a cada
        // "climbAnimationSlowdown" ticks — o resto do tempo mantém o sprite atual na tela. É só
        // isso que deixa a escalada visivelmente mais lenta, sem mexer no run/jump/idle.
        bool advanceClimbFrame = true;
        if (isClimbVisual)
        {
            climbFrameTick++;
            advanceClimbFrame = climbFrameTick >= Mathf.Max(1, climbAnimationSlowdown);
            if (advanceClimbFrame)
            {
                climbFrameTick = 0;
            }
        }

        if (climbVisual == ClimbVisualState.OnLadderIdle)
        {
            // Pose fixa — Mario suspenso no MEIO da escada, esperando comando. Nunca cicla
            // frames aqui, nem sem ladderIdleSprite atribuído: sem isso, ele ficava "andando"
            // parado, com os sprites de escalada trocando sozinhos mesmo sem se mover.
            if (ladderIdleSprite != null)
            {
                spriteRenderer.sprite = ladderIdleSprite;
            }
            else if (climbingSprites != null && climbingSprites.Length > 0)
            {
                spriteRenderer.sprite = climbingSprites[Mathf.Clamp(climbingSpriteIndex, 0, climbingSprites.Length - 1)];
            }
        }
        else if (climbVisual == ClimbVisualState.RestingAtLadderEnd)
        {
            // Pose fixa — acabou de subir/descer, já em pé numa plataforma de verdade. Sem
            // ladderEndIdleSprite atribuído, usa o Idle Sprite normal — faz mais sentido do
            // que continuar com cara de "escalando" quando ele já está apoiado no chão.
            if (ladderEndIdleSprite != null)
            {
                spriteRenderer.sprite = ladderEndIdleSprite;
            }
            else if (idleSprite != null)
            {
                spriteRenderer.sprite = idleSprite;
            }
        }
        else if (climbVisual == ClimbVisualState.StartingClimbDown && climbDownStartSprites != null && climbDownStartSprites.Length > 0)
        {
            // Toca a sequência uma vez só (não faz loop) e segura no último quadro até o
            // trecho terminar e o estado passar pro ciclo normal de escalada.
            spriteRenderer.sprite = climbDownStartSprites[climbDownStartSpriteIndex];
            if (advanceClimbFrame && climbDownStartSpriteIndex < climbDownStartSprites.Length - 1)
            {
                climbDownStartSpriteIndex++;
            }
        }
        else if (climbVisual == ClimbVisualState.FinishingClimbUp && climbFinishSprites != null && climbFinishSprites.Length > 0)
        {
            // Toca a sequência uma vez só (não faz loop) e segura no último quadro —
            // o estado normalmente termina aqui mesmo, quando grounded vira true.
            spriteRenderer.sprite = climbFinishSprites[climbFinishSpriteIndex];
            if (advanceClimbFrame && climbFinishSpriteIndex < climbFinishSprites.Length - 1)
            {
                climbFinishSpriteIndex++;
            }
        }
        else if (climbVisual == ClimbVisualState.Climbing || climbVisual == ClimbVisualState.StartingClimbDown || climbVisual == ClimbVisualState.FinishingClimbUp)
        {
            // Sem sprite/sequência específica atribuída pro estado atual, cai no ciclo normal.
            if (advanceClimbFrame)
            {
                climbingSpriteIndex++;
                if (climbingSpriteIndex >= climbingSprites.Length)
                {
                    climbingSpriteIndex = 0;
                }
            }
            spriteRenderer.sprite = climbingSprites[climbingSpriteIndex];
        }
        else if (!grounded)
        {
            spriteRenderer.sprite = jumpSprite;
        }
        else if (Mathf.Abs(horizontalSpeed) > 0.01f)
        {
            spriteIndex++;
            if (spriteIndex >= runSprites.Length)
            {
                spriteIndex = 0;
            }
            spriteRenderer.sprite = runSprites[spriteIndex];
        }
        else
        {
            spriteRenderer.sprite = idleSprite;
        }
    }
}
