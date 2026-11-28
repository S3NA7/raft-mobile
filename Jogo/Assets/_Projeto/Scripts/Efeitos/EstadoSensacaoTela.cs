using Jogo.Core;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.Progressao;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Efeitos
{
    /// <summary>
    /// Estado de sensação de tela (M2-03): calcula sem alocação por quadro os pulsos sutis de borda
    /// para a HUD (calor nível 3, fôlego &lt; 25% e brilho curto ao subir de nível) e dispara partículas
    /// douradas sutis (≤ 10 partículas) ao subir de nível.
    ///
    /// A HUD (gerenciada pelo Claude) lê as propriedades estáticas 0..1 aqui expostas — sem este script
    /// precisar tocar em HUD*.cs.
    /// </summary>
    public sealed class EstadoSensacaoTela : MonoBehaviour
    {
        private const int MaxParticulasNivel = 10;
        private const float DuracaoBrilhoNivel = 1.35f;

        /// <summary>Intensidade (0..1) do pulso quente nas bordas quando o jogador está em calor nível 3.</summary>
        public static float PulsoCalor { get; private set; }

        /// <summary>Verdadeiro quando o calor nível 3 está causando dano real (sem proteção térmica).</summary>
        public static bool CalorCritico { get; private set; }

        /// <summary>Intensidade (0..1) do pulso de sufoco nas bordas quando submerso com fôlego &lt; 25%.</summary>
        public static float PulsoFolego { get; private set; }

        /// <summary>Intensidade (0..1) do brilho dourado breve na tela ao subir de nível.</summary>
        public static float BrilhoSubidaNivel { get; private set; }

        public static readonly Color CorPulsoCalorCritico = new Color(1.00f, 0.34f, 0.08f, 1f);
        public static readonly Color CorPulsoCalorProtegido = new Color(1.00f, 0.56f, 0.16f, 1f);
        public static readonly Color CorPulsoFolego = new Color(0.08f, 0.36f, 0.65f, 1f);
        public static readonly Color CorBrilhoNivel = new Color(1.00f, 0.84f, 0.34f, 1f);

        private static EstadoSensacaoTela instancia;
        private static bool cenaEscutada;

        private SistemaProgressao progressaoLigada;
        private ParticleSystem particulasNivel;
        private ParticleSystem.Particle[] bufferParticulas;
        private float nivelRestante;
        private float suavizadoCalor;
        private float suavizadoFolego;
        private float faseCalor;
        private float faseFolego;

        /// <summary>
        /// Atalho sem alocação para a HUD: devolve a intensidade (0..1) e a cor do efeito de borda
        /// dominante neste quadro (prioridade: Fôlego &gt; Calor &gt; Subida de Nível).
        /// </summary>
        public static float IntensidadeBordaDominante(out Color cor)
        {
            if (PulsoFolego >= PulsoCalor && PulsoFolego >= BrilhoSubidaNivel && PulsoFolego > 0.002f)
            {
                cor = CorPulsoFolego;
                return PulsoFolego;
            }
            if (PulsoCalor >= BrilhoSubidaNivel && PulsoCalor > 0.002f)
            {
                cor = CalorCritico ? CorPulsoCalorCritico : CorPulsoCalorProtegido;
                return PulsoCalor;
            }
            if (BrilhoSubidaNivel > 0.002f)
            {
                cor = CorBrilhoNivel;
                return BrilhoSubidaNivel;
            }
            cor = Color.clear;
            return 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            if (cenaEscutada)
            {
                SceneManager.sceneLoaded -= AoCarregarCena;
                cenaEscutada = false;
            }
            instancia = null;
            PulsoCalor = 0f;
            CalorCritico = false;
            PulsoFolego = 0f;
            BrilhoSubidaNivel = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InicializarNaAbertura()
        {
            if (!cenaEscutada)
            {
                SceneManager.sceneLoaded += AoCarregarCena;
                cenaEscutada = true;
            }
            CriarSePrecisar();
        }

        private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
        {
            if (modo == LoadSceneMode.Single) CriarSePrecisar();
        }

        private static void CriarSePrecisar()
        {
            if (instancia != null || Partida.Instancia == null) return;
            var obj = new GameObject("Estado sensacao tela");
            obj.AddComponent<EstadoSensacaoTela>();
        }

        private void Awake()
        {
            if (instancia != null && instancia != this)
            {
                Destroy(gameObject);
                return;
            }
            instancia = this;
            bufferParticulas = new ParticleSystem.Particle[MaxParticulasNivel];
            CriarParticulasNivel();
        }

        private void OnEnable()
        {
            OrigemFlutuante.Recentrou += AoRecentrar;
            VincularProgressao();
        }

        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            DesvincularProgressao();
        }

        private void OnDestroy()
        {
            DesvincularProgressao();
            if (instancia == this)
            {
                instancia = null;
                PulsoCalor = 0f;
                CalorCritico = false;
                PulsoFolego = 0f;
                BrilhoSubidaNivel = 0f;
            }
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            RecursosEfeitos.DeslocarParticulas(particulasNivel, deslocamento, ref bufferParticulas);
        }

        private void VincularProgressao()
        {
            SistemaProgressao sistema = SistemaProgressao.Instancia;
            if (sistema == null || progressaoLigada == sistema) return;
            DesvincularProgressao();
            progressaoLigada = sistema;
            progressaoLigada.NivelSubiu += AoSubirNivel;
        }

        private void DesvincularProgressao()
        {
            if (progressaoLigada == null) return;
            progressaoLigada.NivelSubiu -= AoSubirNivel;
            progressaoLigada = null;
        }

        private void AoSubirNivel(int novoNivel)
        {
            nivelRestante = DuracaoBrilhoNivel;
            EmitirParticulasNivel();
        }

        private void Update()
        {
            if (progressaoLigada == null && SistemaProgressao.Instancia != null)
                VincularProgressao();

            float dt = PausaJogo.Pausado ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
            float dtUi = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            AtualizarCalor(dt);
            AtualizarFolego(dt);
            AtualizarBrilhoNivel(dtUi);
        }

        private void AtualizarCalor(float dt)
        {
            if (dt <= 0f) return;

            int nivel = SistemaCalor.NivelAtual;
            bool tomandoDano = nivel >= 3 && SistemaCalor.TomandoDano;
            CalorCritico = tomandoDano;

            float alvoBase = tomandoDano ? 1f : (nivel >= 3 ? 0.30f : 0f);
            suavizadoCalor = Mathf.Lerp(suavizadoCalor, alvoBase, 1f - Mathf.Exp(-5f * dt));
            if (suavizadoCalor < 0.004f)
            {
                suavizadoCalor = 0f;
                PulsoCalor = 0f;
                return;
            }

            float freq = tomandoDano ? 4.4f : 2.1f;
            faseCalor = Mathf.Repeat(faseCalor + dt * freq, Mathf.PI * 2f);
            float onda = 0.5f + 0.5f * Mathf.Sin(faseCalor);
            PulsoCalor = Mathf.Clamp01(suavizadoCalor * Mathf.Lerp(0.24f, 0.48f, onda));
        }

        private void AtualizarFolego(float dt)
        {
            if (dt <= 0f) return;

            Partida partida = Partida.Instancia;
            JogadorControle jogador = partida != null ? partida.Jogador : null;
            float fracao = jogador != null ? jogador.FracaoOxigenio : 1f;
            bool alerta = jogador != null && jogador.CabecaSubmersa && fracao < 0.25f;

            float urgencia = alerta ? Mathf.Clamp01(1f - fracao / 0.25f) : 0f;
            float alvoBase = alerta ? Mathf.Lerp(0.45f, 1f, urgencia) : 0f;
            suavizadoFolego = Mathf.Lerp(suavizadoFolego, alvoBase, 1f - Mathf.Exp(-6.5f * dt));
            if (suavizadoFolego < 0.004f)
            {
                suavizadoFolego = 0f;
                PulsoFolego = 0f;
                return;
            }

            float freq = Mathf.Lerp(4.8f, 8.6f, urgencia);
            faseFolego = Mathf.Repeat(faseFolego + dt * freq, Mathf.PI * 2f);
            // Duplo batimento suave (sensação de falta de ar).
            float onda = 0.5f + 0.5f * Mathf.Sin(faseFolego);
            PulsoFolego = Mathf.Clamp01(suavizadoFolego * Mathf.Lerp(0.26f, 0.58f, onda * onda));
        }

        private void AtualizarBrilhoNivel(float dt)
        {
            if (nivelRestante <= 0f)
            {
                BrilhoSubidaNivel = 0f;
                return;
            }
            nivelRestante = Mathf.Max(0f, nivelRestante - dt);
            float u = 1f - nivelRestante / DuracaoBrilhoNivel; // 0..1
            float subida = Mathf.Clamp01(u / 0.16f);
            float descida = Mathf.Clamp01((1f - u) / 0.84f);
            BrilhoSubidaNivel = subida * descida * descida * 0.42f;
        }

        private void CriarParticulasNivel()
        {
            var filho = new GameObject("ParticulasSubidaNivel");
            filho.transform.SetParent(transform, false);
            particulasNivel = filho.AddComponent<ParticleSystem>();
            particulasNivel.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particulasNivel.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.48f, 0.95f),
                new Color(1.00f, 0.76f, 0.24f, 0.85f));
            main.gravityModifier = -0.14f; // sobe suavemente
            main.maxParticles = MaxParticulasNivel; // <= 10
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emissao = particulasNivel.emission;
            emissao.enabled = false;

            var forma = particulasNivel.shape;
            forma.enabled = true;
            forma.shapeType = ParticleSystemShapeType.Sphere;
            forma.radius = 0.75f;

            var corVida = particulasNivel.colorOverLifetime;
            corVida.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.72f), 0f),
                    new GradientColorKey(new Color(1.00f, 0.78f, 0.26f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.18f),
                    new GradientAlphaKey(0f, 1f),
                });
            corVida.color = grad;

            var tamanho = particulasNivel.sizeOverLifetime;
            tamanho.enabled = true;
            tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 0.15f));

            var psr = filho.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            RecursosEfeitos.ConfigurarRendererBarato(psr, RecursosEfeitos.ObterMaterialParticulaAditiva());
        }

        private void EmitirParticulasNivel()
        {
            if (particulasNivel == null) return;
            Camera cam = RecursosEfeitos.ObterCameraPrincipal();
            if (cam == null) return;

            Transform t = cam.transform;
            Vector3 centro = t.position + t.forward * 1.45f - t.up * 0.25f;
            var ep = new ParticleSystem.EmitParams
            {
                position = centro,
                applyShapeToPosition = true,
            };
            particulasNivel.Emit(ep, MaxParticulasNivel);
        }
    }
}
