// Filtro CRT do Donkey Pilot (Camada de Apresentação).
//
// Recebe a imagem do jogo na resolução nativa (256x320, ou um pouco mais se a tela tiver
// outra proporção) e desenha cada pixel do jogo como numa TV de tubo, alinhado 1:1 com a
// grade de pixels do jogo: cada pixel vira uma linha de varredura e uma tríade RGB de fósforo.
//
// Quem preenche _MainTex/_SourceSize é o CRTFilter.cs. Todos os outros valores são ajustados
// no material Assets/Resources/CRTFilter.mat (dá pra mexer com o jogo rodando).
Shader "DonkeyPilot/CRTFilter"
{
    Properties
    {
        [HideInInspector] _MainTex ("Imagem do jogo (preenchida pelo script)", 2D) = "black" {}
        [Toggle] _Enabled ("Filtro ligado", Float) = 1

        [Header(Borrao horizontal do feixe)]
        _HorizontalBlur ("Borrao horizontal (pixels do jogo)", Range(0.05, 1.5)) = 0.38
        _Convergence ("Desalinhamento RGB (pixels do jogo)", Range(0, 1)) = 0

        [Header(Linhas de varredura)]
        _ScanlineStrength ("Intensidade", Range(0, 1)) = 0.55
        _BeamMin ("Espessura do feixe em cor escura", Range(0.1, 1)) = 0.22
        _BeamMax ("Espessura do feixe em cor clara", Range(0.1, 1)) = 0.32

        [Header(Pontos da tela)]
        _MaskGap ("Separacao entre pixels (preto)", Range(0, 1)) = 0.15
        _MaskStrength ("Mascara colorida RGB (0 = preto e branco)", Range(0, 1)) = 0

        [Header(Brilho)]
        _GlowStrength ("Glow (halo de luz)", Range(0, 1)) = 0.06
        _GlowRadius ("Raio do glow (pixels do jogo)", Range(0.5, 2.5)) = 1
        _Brightness ("Brilho geral", Range(0.5, 3)) = 1.2
        _Saturation ("Saturacao", Range(0, 2)) = 1

        [Header(Tela)]
        _Curvature ("Curvatura", Range(0, 0.25)) = 0

        [Header(Vinheta bordas escuras)]
        _Vignette ("Intensidade", Range(0, 1)) = 0.3
        _VignetteSize ("Tamanho da area clara", Range(0, 0.7)) = 0.4
        _VignetteSoftness ("Suavidade da transicao", Range(0.05, 1)) = 0.55

        [Header(Filme antigo)]
        _Grain ("Granulacao (ruido)", Range(0, 0.5)) = 0.06
        _GrainSize ("Tamanho do grao (pixels da tela)", Range(1, 6)) = 2
        _GrainSpeed ("Quadros por segundo do grao", Range(1, 60)) = 24
        _Flicker ("Flicker (oscilacao de brilho)", Range(0, 0.5)) = 0.08
        _FlickerSpeed ("Velocidade do flicker", Range(1, 30)) = 12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "CRT"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Enabled;
                float _HorizontalBlur;
                float _Convergence;
                float _ScanlineStrength;
                float _BeamMin;
                float _BeamMax;
                float _MaskStrength;
                float _MaskGap;
                float _GlowStrength;
                float _GlowRadius;
                float _Brightness;
                float _Saturation;
                float _Curvature;
                float _Vignette;
                float _VignetteSize;
                float _VignetteSoftness;
                float _Grain;
                float _GrainSize;
                float _GrainSpeed;
                float _Flicker;
                float _FlickerSpeed;
            CBUFFER_END

            // Número pseudoaleatório 0..1 a partir de uma posição (hash sem seno, estável em GPU)
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // (largura, altura, 1/largura, 1/altura) da imagem do jogo — vem do CRTFilter.cs
            float4 _SourceSize;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // Lê um pixel exato do jogo (sem filtro), com as bordas presas
            float3 Fetch(int x, int y)
            {
                int2 coord = clamp(int2(x, y), int2(0, 0), int2(_SourceSize.xy) - 1);
                return LOAD_TEXTURE2D(_MainTex, coord).rgb;
            }

            // Uma linha do jogo vista pelo feixe: borrão gaussiano só na horizontal, com o
            // vermelho e o azul levemente deslocados (convergência imperfeita de um CRT).
            float3 BeamRow(int row, float x)
            {
                float3 sum = 0;
                float3 weightSum = 0;
                int firstTexel = (int)floor(x - 0.5);
                float invTwoSigma2 = 1.0 / (2.0 * _HorizontalBlur * _HorizontalBlur);
                float3 sampleX = x + float3(-_Convergence, 0.0, _Convergence);

                [unroll]
                for (int i = -2; i <= 3; i++)
                {
                    int texel = firstTexel + i;
                    float3 d = (texel + 0.5) - sampleX;
                    float3 w = exp(-d * d * invTwoSigma2);
                    sum += Fetch(texel, row) * w;
                    weightSum += w;
                }
                return sum / max(weightSum, 1e-4);
            }

            // Halo de luz em volta das partes claras
            float3 Glow(float2 pos)
            {
                float3 sum = 0;
                float weightSum = 0;
                int2 baseTexel = (int2)floor(pos);
                float invTwoSigma2 = 1.0 / (2.0 * _GlowRadius * _GlowRadius);

                [unroll]
                for (int gy = -2; gy <= 2; gy++)
                {
                    [unroll]
                    for (int gx = -2; gx <= 2; gx++)
                    {
                        int2 texel = baseTexel + int2(gx, gy);
                        float2 d = (texel + 0.5) - pos;
                        float w = exp(-dot(d, d) * invTwoSigma2);
                        sum += Fetch(texel.x, texel.y) * w;
                        weightSum += w;
                    }
                }
                return sum / weightSum;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                // Quantos pixels da tela cada pixel do jogo ocupa. Com menos de ~3 não sobra
                // espaço pra desenhar a linha escura nem o vão entre pixels: o efeito vai sumindo
                // em vez de virar listras/cor errada. (Calculado antes de qualquer "if".)
                float screenPixelsPerTexel = 1.0 / max(fwidth(uv.y * _SourceSize.y), 1e-4);
                float detail = saturate((screenPixelsPerTexel - 1.5) / 1.5);

                // Curvatura do tubo (0 = tela reta)
                float2 centered = uv * 2.0 - 1.0;
                centered *= 1.0 + _Curvature * (centered.yx * centered.yx);
                uv = centered * 0.5 + 0.5;
                if (any(uv < 0.0) || any(uv > 1.0))
                {
                    return float4(0, 0, 0, 1);
                }

                // Posição em pixels do jogo (1 unidade = 1 pixel da imagem 256x320)
                float2 pos = uv * _SourceSize.xy;

                if (_Enabled < 0.5)
                {
                    return float4(Fetch((int)pos.x, (int)pos.y), 1.0);
                }

                // Linhas de varredura: cada linha do jogo é um feixe gaussiano na vertical;
                // cores claras deixam o feixe mais grosso (como num CRT de verdade).
                int centerRow = (int)floor(pos.y);
                float3 flat = BeamRow(centerRow, pos.x);
                float3 scan = 0;

                [unroll]
                for (int r = -1; r <= 1; r++)
                {
                    int row = centerRow + r;
                    float3 c = (r == 0) ? flat : BeamRow(row, pos.x);
                    float dy = (row + 0.5) - pos.y;
                    float3 sigma = lerp(_BeamMin.xxx, _BeamMax.xxx, saturate(c));
                    scan += c * exp(-(dy * dy) / (2.0 * sigma * sigma));
                }
                float3 color = lerp(flat, scan, _ScanlineStrength * detail);

                // Pontos da tela: vão escuro (neutro, preto) entre um pixel do jogo e o outro.
                // Junto com as linhas de varredura forma a grade de "pontinhos".
                float phase = frac(pos.x);
                float edge = abs(phase - 0.5) * 2.0;
                color *= 1.0 - _MaskGap * detail * smoothstep(0.5, 1.0, edge);

                // Máscara colorida opcional (tríade R, G, B dentro de cada pixel do jogo).
                // Desligada por padrão: deixa a imagem esverdeada em telas pequenas.
                float3 triadCenters = float3(1.0 / 6.0, 0.5, 5.0 / 6.0);
                float3 mask = 0.5 + 0.5 * cos(6.2831853 * (phase - triadCenters));
                color *= lerp(float3(1.0, 1.0, 1.0), 2.0 * mask, _MaskStrength * detail);

                // Brilho, saturação e glow
                color *= _Brightness;
                float luma = dot(color, float3(0.2126, 0.7152, 0.0722));
                color = lerp(luma.xxx, color, _Saturation);
                color += Glow(pos) * _GlowStrength;

                // Vinheta: escurecimento suave do centro pras bordas
                float distanceFromCenter = length(uv - 0.5) * 1.4142; // 0 no centro, 1 nos cantos
                float vignette = 1.0 - smoothstep(_VignetteSize, _VignetteSize + _VignetteSoftness, distanceFromCenter);
                color *= lerp(1.0, vignette, _Vignette);

                // Flicker de projetor antigo: o brilho da imagem inteira oscila um pouco, mudando
                // de valor alguns "quadros" por segundo. Só escurece (os brancos já estão no
                // máximo, então clarear não aparecia), e de vez em quando dá uma "piscada" mais forte.
                color = saturate(color);
                float flickerFrame = floor(_Time.y * _FlickerSpeed);
                float flickerDip = step(0.88, Hash12(float2(flickerFrame, 3.71))); // ~12% dos quadros
                float flicker = 1.0 - _Flicker * Hash12(float2(flickerFrame, 7.13)) - _Flicker * 0.6 * flickerDip;
                color *= flicker;

                // Granulação de filme: ruído preto e branco que muda a cada quadro do filme
                float grainFrame = floor(_Time.y * _GrainSpeed);
                float2 grainCell = floor(input.positionCS.xy / _GrainSize);
                float grain = Hash12(grainCell + grainFrame * float2(37.17, 91.31)) - 0.5;
                color *= 1.0 + grain * 2.0 * _Grain;
                color += grain * _Grain * 0.04; // um pouco de grão também nas partes pretas

                return float4(max(color, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
