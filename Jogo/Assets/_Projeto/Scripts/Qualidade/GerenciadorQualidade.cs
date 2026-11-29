using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Qualidade automática (seção 3 do plano). Mede o tempo de trabalho de cada quadro (CPU e GPU,
    /// pelo FrameTimingManager) e o aquecimento do Android, e aplica o que o <see cref="DecisorQualidade"/>
    /// mandar: baixar/subir a resolução em degraus ou trocar o perfil (Baixo, Médio, Alto).
    /// Também ajusta o antisserrilhado da câmera de cada perfil (FXAA no Médio).
    ///
    /// Existe em todos os builds. No editor a troca automática fica desligada.
    /// </summary>
    public class GerenciadorQualidade : MonoBehaviour
    {
        private const float IntervaloDecisao = 0.5f;
        private const float IntervaloTermico = 2f;

        public static GerenciadorQualidade Instancia { get; private set; }

        private ConfiguracaoQualidade config;
        private DecisorQualidade decisor;
        private float[] escalaBase;
        private readonly FrameTiming[] tempos = new FrameTiming[1];

        // Trecho de 0,5 s sendo medido.
        private float relogioDecisao;
        private float relogioTermico;
        private int quadrosNoTrecho;
        private float somaTrabalho;
        private float somaCpu;
        private float somaGpu;
        private int estadoTermico = SensoresAndroid.SemDado;
        private bool automatica;
        private float aquecimentoRestante;

        // Câmera já ajustada e como ela era antes (o FXAA precisa do pós-processamento ligado).
        private Camera cameraAjustada;
        private bool posOriginal;
        private AntialiasingMode antisserrilhadoOriginal;

        /// <summary>Perfil atual (0 = Baixo, 1 = Médio, 2 = Alto).</summary>
        public int Perfil => decisor.Perfil;

        /// <summary>Resolução de render em uso (fração da tela).</summary>
        public float Escala => escalaBase[decisor.Perfil] * decisor.FatorResolucao;

        /// <summary>Médias do último trecho de 0,5 s, em ms (0 se o aparelho não informar).</summary>
        public float MediaCpuMs { get; private set; }
        public float MediaGpuMs { get; private set; }
        public float MediaTrabalhoMs { get; private set; }

        /// <summary>Quantos trechos de 0,5 s já fecharam (muda a cada média nova) e quantos quadros teve o último.</summary>
        public int TrechosFechados { get; private set; }
        public int QuadrosDoUltimoTrecho { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Criar()
        {
            if (Instancia != null) return;
            var objeto = new GameObject("GerenciadorQualidade");
            DontDestroyOnLoad(objeto);
            objeto.AddComponent<GerenciadorQualidade>();
        }

        private void Awake()
        {
            Instancia = this;
            config = ConfiguracaoQualidade.Atual;
            int niveis = QualitySettings.count;
            escalaBase = new float[niveis];
            for (int i = 0; i < niveis; i++)
            {
                var urp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                escalaBase[i] = urp != null ? urp.renderScale : 1f;
            }
            decisor = new DecisorQualidade(config.Regras, QualitySettings.GetQualityLevel(), niveis - 1);
            automatica = config.automatica && !Application.isEditor;
            aquecimentoRestante = config.segundosAquecimento;
            AplicarEscala();
            AjustarCamera();
            SceneManager.sceneLoaded += AoCarregarCena;
            Debug.Log($"[Qualidade] início: perfil {NomePerfil()} · escala {Escala:0.00} · automática {(automatica ? "sim" : "não")}");
        }

        private void Start() => ParticulasPorPerfil.CobrirCena();

        // M5-02: cenas aditivas (ilhas) trazem partículas novas.
        private void AoCarregarCena(Scene cena, LoadSceneMode modo) => ParticulasPorPerfil.CobrirCena();

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= AoCarregarCena;
            if (Instancia == this) Instancia = null;
        }

        private void OnApplicationPause(bool pausado)
        {
            // Voltar do segundo plano também tem quadros lentos que não são do jogo.
            if (!pausado) { aquecimentoRestante = config.segundosAquecimento; descartarQuadro = true; }
        }

        private bool descartarQuadro;

        private void OnApplicationFocus(bool focado)
        {
            // Sem foco (notificação/janela do sistema) o jogo congela sem pausar: não é para baixar a qualidade.
            if (focado) { aquecimentoRestante = config.segundosAquecimento; descartarQuadro = true; }
        }

        /// <summary>Liga a troca automática ou fixa um perfil (para a tela de configurações, C2-09).</summary>
        public void DefinirModo(bool trocaAutomatica, int perfilFixo)
        {
            automatica = trocaAutomatica && !Application.isEditor;
            int perfil = Mathf.Clamp(perfilFixo, 0, escalaBase.Length - 1);
            decisor = new DecisorQualidade(config.Regras, perfil, escalaBase.Length - 1);
            QualitySettings.SetQualityLevel(perfil, true);
            AplicarEscala();
            AjustarCamera();
            Debug.Log($"[Qualidade] modo: {(automatica ? "automático" : "fixo")} · perfil {NomePerfil()}");
        }

        private void Update()
        {
            // A cena pode trocar a câmera (ex.: recarregar): ajusta a nova.
            if (Camera.main != cameraAjustada) AjustarCamera();

            float dt = Time.unscaledDeltaTime;
            if (descartarQuadro)
            {
                // Quadro da volta: contém o tempo parado. Zera o trecho e começa o aquecimento do zero.
                descartarQuadro = false;
                relogioDecisao = 0f;
                quadrosNoTrecho = 0;
                somaTrabalho = somaCpu = somaGpu = 0f;
                return;
            }
            MedirQuadro(dt);

            relogioTermico += dt;
            if (relogioTermico >= IntervaloTermico)
            {
                relogioTermico = 0f;
                estadoTermico = SensoresAndroid.EstadoTermico();
            }

            relogioDecisao += dt;
            if (relogioDecisao < IntervaloDecisao) return;

            float trecho = relogioDecisao;
            MediaTrabalhoMs = somaTrabalho / Mathf.Max(1, quadrosNoTrecho);
            MediaCpuMs = somaCpu / Mathf.Max(1, quadrosNoTrecho);
            MediaGpuMs = somaGpu / Mathf.Max(1, quadrosNoTrecho);
            QuadrosDoUltimoTrecho = quadrosNoTrecho;
            TrechosFechados++;
            relogioDecisao = 0f;
            quadrosNoTrecho = 0;
            somaTrabalho = somaCpu = somaGpu = 0f;

            if (aquecimentoRestante > 0f)
            {
                aquecimentoRestante -= trecho;
                return;
            }
            if (!automatica) return;
            AcaoQualidade acao = decisor.Atualizar(trecho, MediaTrabalhoMs, estadoTermico);
            if (acao != AcaoQualidade.Nenhuma) Aplicar(acao);
        }

        /// <summary>
        /// Tempo de trabalho do quadro: o maior entre a CPU principal, a CPU de renderização e a GPU.
        /// No Unity 6.3 o tempo da CPU principal já vem sem a espera do limite de 60 fps (medido no
        /// S24 FE: descontar a espera de novo dava número negativo). Se o aparelho não informar, usa o
        /// tempo total do quadro (aí só serve para baixar, nunca para subir).
        /// </summary>
        private void MedirQuadro(float dt)
        {
            float trabalho = dt * 1000f;
            float cpu = 0f;
            float gpu = 0f;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, tempos) > 0)
            {
                cpu = (float)tempos[0].cpuMainThreadFrameTime;
                gpu = (float)tempos[0].gpuFrameTime;
                float maior = Mathf.Max(cpu, Mathf.Max((float)tempos[0].cpuRenderThreadFrameTime, gpu));
                if (maior > 0f) trabalho = maior;
            }
            quadrosNoTrecho++;
            somaTrabalho += trabalho;
            somaCpu += cpu;
            somaGpu += gpu;
        }

        private void Aplicar(AcaoQualidade acao)
        {
            if (acao == AcaoQualidade.BaixarPerfil || acao == AcaoQualidade.SubirPerfil)
            {
                QualitySettings.SetQualityLevel(decisor.Perfil, true);
                AjustarCamera();
            }
            AplicarEscala();
            Debug.Log($"[Qualidade] {acao}: perfil {NomePerfil()} · escala {Escala:0.00} · " +
                      $"trabalho {MediaTrabalhoMs:0.0} ms · aquecimento {estadoTermico}");
        }

        /// <summary>Muda a resolução de render do perfil atual. No editor não mexe (o asset seria salvo).</summary>
        private void AplicarEscala()
        {
            if (Application.isEditor) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = Escala;
        }

        // E13: distância (m) a partir da qual as peças pequenas das ilhas somem, por perfil (0 = o mais alto).
        // Por perfil (0 Baixo, 1 Médio, 2 Alto). Estava invertido (o Baixo via detalhe até 90 m e o Alto só até 60 m;
        // achado no M5-01).
        private static readonly float[] DistanciaDetalhe = { 45f, 60f, 90f };
        private readonly float[] distanciasCamadas = new float[32];

        private void AjustarCamera()
        {
            // M5-02: metade das partículas no Médio e no Baixo (overdraw de transparência).
            ParticulasPorPerfil.DefinirFator(decisor.Perfil >= QualitySettings.count - 1 ? 1f : 0.5f);
            Camera camera = Camera.main;
            if (camera == null) return;
            int perfilDetalhe = Mathf.Clamp(decisor.Perfil, 0, DistanciaDetalhe.Length - 1);
            distanciasCamadas[Jogo.Mundo.RaizIlha.CamadaDetalhe] = DistanciaDetalhe[perfilDetalhe];
            camera.layerCullSpherical = true;
            camera.layerCullDistances = distanciasCamadas; // o Unity copia: sem lixo por quadro (só ao trocar de perfil)
            UniversalAdditionalCameraData dados = camera.GetUniversalAdditionalCameraData();
            if (camera != cameraAjustada)
            {
                // Devolve a câmera anterior como ela era, antes de passar para a nova.
                if (cameraAjustada != null)
                {
                    UniversalAdditionalCameraData anterior = cameraAjustada.GetUniversalAdditionalCameraData();
                    anterior.antialiasing = antisserrilhadoOriginal;
                    anterior.renderPostProcessing = posOriginal;
                }
                cameraAjustada = camera;
                posOriginal = dados.renderPostProcessing;
                antisserrilhadoOriginal = dados.antialiasing;
            }
            AntialiasingMode modo = decisor.Perfil < config.antisserrilhado.Length ? config.antisserrilhado[decisor.Perfil] : AntialiasingMode.None;
            dados.antialiasing = modo;
            // FXAA e SMAA rodam na etapa de pós-processamento do URP. O pós-processamento do jogo
            // (P1-05) fica ligado do Médio para cima; no Baixo, só se o antisserrilhado precisar.
            dados.renderPostProcessing = modo != AntialiasingMode.None || (posOriginal && decisor.Perfil > 0);
        }

        private string NomePerfil()
        {
            string[] nomes = QualitySettings.names;
            return decisor.Perfil < nomes.Length ? nomes[decisor.Perfil] : decisor.Perfil.ToString();
        }
    }
}
