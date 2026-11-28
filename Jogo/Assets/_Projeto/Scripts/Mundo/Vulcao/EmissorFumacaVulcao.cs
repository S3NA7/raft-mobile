using UnityEngine;

namespace Jogo.Mundo.Vulcao
{
    /// <summary>
    /// Controlador leve de partículas macias da Ilha Vulcão (M1-09: pluma da cratera e jatos de vapor).
    /// Reaproveita o pool interno fixo do <see cref="ParticleSystem"/> travado em no máximo 12 partículas
    /// por emissor (zero Instantiate/Destroy, zero alocação por quadro), pré-aquece a pluma ao ligar
    /// para evitar atraso visual ao carregar o lote da ilha, adapta a taxa de emissão ao perfil de qualidade
    /// e tinge suavemente a fumaça conforme a luz do dia via <see cref="MaterialPropertyBlock"/>.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class EmissorFumacaVulcao : MonoBehaviour
    {
        public const int MaxParticulasLimite = 12;

        [Tooltip("Teto estrito de partículas simultâneas neste emissor (sempre limitado a 12).")]
        [Range(1, MaxParticulasLimite)]
        [SerializeField] private int maxParticulas = 10;

        [Tooltip("Taxa base de emissão por segundo no perfil Alto.")]
        [Min(0.1f)]
        [SerializeField] private float taxaEmissaoBase = 1.15f;

        [Tooltip("Segundos de pré-simulação ao ativar o emissor, para a pluma já nascer formada.")]
        [Min(0f)]
        [SerializeField] private float tempoPreAquecimento = 9.5f;

        [Tooltip("Fator de escala da emissão nos perfis Médio e Baixo para controlar overdraw.")]
        [Range(0.4f, 1f)]
        [SerializeField] private float fatorQualidadeMedia = 0.85f;

        [Range(0.4f, 1f)]
        [SerializeField] private float fatorQualidadeBaixa = 0.72f;

        [Tooltip("Adapta suavemente o tom da fumaça ao ciclo dia/entardecer/noite sem instanciar material.")]
        [SerializeField] private bool seguirLuzDoDia = true;

        [Range(0f, 1f)]
        [SerializeField] private float forcaTinturaCeu = 0.35f;

        [Range(0.2f, 1f)]
        [SerializeField] private float brilhoMinimoNoite = 0.42f;

        private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

        private ParticleSystem sistema;
        private ParticleSystemRenderer renderizador;
        private MaterialPropertyBlock blocoPropriedades;
        private int qualidadeAplicada = -1;
        private Color corAplicada = new Color(-1f, -1f, -1f, -1f);

        private void Awake()
        {
            GarantirComponentes();
        }

        private void OnEnable()
        {
            GarantirComponentes();
            if (sistema == null) return;

            AplicarLimiteEQualidade(forcar: true);
            AtualizarCorDoDia(forcar: true);

            // Pré-aquece a pluma de forma determinística no pool fixo do ParticleSystem.
            sistema.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (tempoPreAquecimento > 0.01f)
                sistema.Simulate(tempoPreAquecimento, withChildren: false, restart: true, fixedTimeStep: false);
            sistema.Play(false);
        }

        private void OnDisable()
        {
            if (sistema != null)
                sistema.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Update()
        {
            if (sistema == null) return;
            AplicarLimiteEQualidade(forcar: false);
            if (seguirLuzDoDia)
                AtualizarCorDoDia(forcar: false);
        }

        private void GarantirComponentes()
        {
            if (sistema == null) sistema = GetComponent<ParticleSystem>();
            if (renderizador == null) renderizador = GetComponent<ParticleSystemRenderer>();
            if (blocoPropriedades == null) blocoPropriedades = new MaterialPropertyBlock();
        }

        private void AplicarLimiteEQualidade(bool forcar)
        {
            int nivel = QualitySettings.GetQualityLevel();
            if (!forcar && nivel == qualidadeAplicada) return;
            qualidadeAplicada = nivel;

            float fator = nivel <= 0 ? fatorQualidadeBaixa
                        : nivel == 1 ? fatorQualidadeMedia
                        : 1f;

            int teto = Mathf.Clamp(maxParticulas, 1, MaxParticulasLimite);
            ParticleSystem.MainModule principal = sistema.main;
            principal.maxParticles = teto;

            ParticleSystem.EmissionModule emissao = sistema.emission;
            emissao.rateOverTime = taxaEmissaoBase * fator;
        }

        private void AtualizarCorDoDia(bool forcar)
        {
            if (renderizador == null || blocoPropriedades == null) return;

            Color alvo = Color.white;
            MomentoDoDia momento = CicloDia.Atual;
            // Se CicloDia ainda não rodou (cena isolada), mantém branco neutro.
            if (momento.luzCor.a > 0.01f || momento.nuvemClara.a > 0.01f)
            {
                Color tomAtmosfera = Color.Lerp(momento.nuvemClara, momento.luzCor, 0.35f);
                float lum = tomAtmosfera.r * 0.299f + tomAtmosfera.g * 0.587f + tomAtmosfera.b * 0.114f;
                float piso = Mathf.Max(brilhoMinimoNoite, lum);
                if (lum > 0.001f && piso > lum)
                {
                    float ganho = piso / lum;
                    tomAtmosfera.r = Mathf.Clamp01(tomAtmosfera.r * ganho);
                    tomAtmosfera.g = Mathf.Clamp01(tomAtmosfera.g * ganho);
                    tomAtmosfera.b = Mathf.Clamp01(tomAtmosfera.b * ganho);
                }
                else if (lum <= 0.001f)
                {
                    tomAtmosfera = new Color(piso, piso, piso, 1f);
                }

                alvo = Color.Lerp(Color.white, tomAtmosfera, forcaTinturaCeu);
                alvo.a = 1f;
            }

            if (!forcar
                && Mathf.Abs(alvo.r - corAplicada.r) < 0.006f
                && Mathf.Abs(alvo.g - corAplicada.g) < 0.006f
                && Mathf.Abs(alvo.b - corAplicada.b) < 0.006f)
            {
                return;
            }

            corAplicada = alvo;
            Color corShader = QualitySettings.activeColorSpace == ColorSpace.Linear ? alvo.linear : alvo;
            corShader.a = 1f;
            blocoPropriedades.SetColor(IdBaseColor, corShader);
            renderizador.SetPropertyBlock(blocoPropriedades);
        }
    }
}
