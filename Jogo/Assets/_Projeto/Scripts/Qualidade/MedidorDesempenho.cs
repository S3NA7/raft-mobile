using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Medidor de desempenho do APK de teste (símbolo JOGO_TESTE). Não existe no jogo final.
    ///
    /// - Na tela (topo, no meio): fps, ms por quadro, pior quadro, memória, coletas de lixo, aquecimento
    ///   e o que a placa de vídeo desenha por quadro (chamadas de desenho, lotes, SetPass e triângulos, P0-04).
    /// - No logcat, a cada 10 s, uma linha "[Desempenho] chave=valor ..." que o
    ///   ferramentas\desempenho.ps1 lê para resumir a sessão.
    /// </summary>
    public class MedidorDesempenho : MonoBehaviour
    {
        /// <summary>Média e pico do que foi desenhado por quadro numa janela de tempo (sem lixo).</summary>
        private sealed class ContagemDesenho
        {
            private long somaDesenhos, somaLotes, somaSetPass, somaTriangulos;
            private int quadros;

            public long MaxDesenhos { get; private set; }
            public long MaxTriangulos { get; private set; }
            /// <summary>Os contadores do Unity trouxeram algum valor? (podem faltar fora do APK de desenvolvimento)</summary>
            public bool TemDado => quadros > 0 && somaDesenhos > 0;
            public float MediaDesenhos => quadros > 0 ? (float)somaDesenhos / quadros : 0f;
            public float MediaLotes => quadros > 0 ? (float)somaLotes / quadros : 0f;
            public float MediaSetPass => quadros > 0 ? (float)somaSetPass / quadros : 0f;
            public float MediaTriangulos => quadros > 0 ? (float)somaTriangulos / quadros : 0f;

            public void Registrar(long desenhos, long lotes, long setPass, long triangulos)
            {
                quadros++;
                somaDesenhos += desenhos;
                somaLotes += lotes;
                somaSetPass += setPass;
                somaTriangulos += triangulos;
                if (desenhos > MaxDesenhos) MaxDesenhos = desenhos;
                if (triangulos > MaxTriangulos) MaxTriangulos = triangulos;
            }

            public void Zerar()
            {
                somaDesenhos = somaLotes = somaSetPass = somaTriangulos = 0;
                quadros = 0;
                MaxDesenhos = MaxTriangulos = 0;
            }
        }

        private const float IntervaloTela = 0.5f;
        private const float IntervaloLog = 10f;
        private const float IntervaloSensores = 2f;
        private const float Megabyte = 1024f * 1024f;

        /// <summary>
        /// Segundos ignorados logo depois de abrir: o carregamento tem meta própria (até 10 s, seção 3
        /// do plano) e não conta como travada de jogo.
        /// </summary>
        private const float Aquecimento = 5f;

        private readonly AmostrasDesempenho amostrasTela = new AmostrasDesempenho();
        private readonly AmostrasDesempenho amostrasLog = new AmostrasDesempenho();
        private readonly ContagemDesenho desenhoTela = new ContagemDesenho();
        private readonly ContagemDesenho desenhoLog = new ContagemDesenho();

        // Contadores do Unity sobre o que foi desenhado no quadro anterior (P0-04).
        private ProfilerRecorder gravadorDesenhos;
        private ProfilerRecorder gravadorLotes;
        private ProfilerRecorder gravadorSetPass;
        private ProfilerRecorder gravadorTriangulos;

        // CPU, GPU e trabalho de TODOS os trechos de 0,5 s do GerenciadorQualidade dentro da janela do
        // log (ponderados pelos quadros de cada trecho), não só do último.
        private int trechoLido = -1;
        private bool descartarProximoTrecho = true; // trecho que começou no aquecimento ou na pausa
        private float somaCpuLog, somaGpuLog, somaTrabalhoLog;
        private int quadrosCpuLog;
        private readonly StringBuilder texto = new StringBuilder(200);

        private Text rotulo;
        private static MedidorDesempenho instancia;

        /// <summary>O medidor existe neste build? (só no APK de teste)</summary>
        public static bool Existe => instancia != null;

        /// <summary>Medidor visível na tela? (o resumo no logcat continua mesmo escondido)</summary>
        public static bool Visivel
        {
            get => instancia != null && instancia.GetComponent<Canvas>().enabled;
            set { if (instancia != null) instancia.GetComponent<Canvas>().enabled = value; }
        }
        private float relogioTela;
        private float relogioLog;
        private float relogioSensores;
        private float tempoSessao;
        private float tempoAquecendo;
        private int coletasNoInicio;
        private int estadoTermico = SensoresAndroid.SemDado;
        private float folgaTermica = SensoresAndroid.SemDado;
        private bool voltouDaPausa;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Criar()
        {
#if JOGO_TESTE
            // Sem pilha de chamadas nos Debug.Log: o logcat fica limpo e o log custa menos.
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            var objeto = new GameObject("MedidorDesempenho");
            DontDestroyOnLoad(objeto);
            objeto.AddComponent<MedidorDesempenho>();
#endif
        }

        private void Start()
        {
            instancia = this;
            MontarTela();
            LerSensores();
            coletasNoInicio = System.GC.CollectionCount(0);
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[Desempenho] inicio aparelho={0} android={1} unity={2} tela={3}x{4} hz={5:0} alvo_fps={6}",
                SystemInfo.deviceModel.Replace(' ', '_'), SystemInfo.operatingSystem.Replace(' ', '_'),
                Application.unityVersion, Screen.width, Screen.height,
                Screen.currentResolution.refreshRateRatio.value, Application.targetFrameRate));
        }

        private void OnEnable()
        {
            gravadorDesenhos = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            gravadorLotes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            gravadorSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            gravadorTriangulos = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        private void OnDisable()
        {
            gravadorDesenhos.Dispose();
            gravadorLotes.Dispose();
            gravadorSetPass.Dispose();
            gravadorTriangulos.Dispose();
        }

        /// <summary>O trecho de 0,5 s em andamento começou no aquecimento ou na pausa: não entra na média.</summary>
        private void IgnorarTrechoAtual()
        {
            GerenciadorQualidade gerenciador = GerenciadorQualidade.Instancia;
            trechoLido = gerenciador != null ? gerenciador.TrechosFechados : -1;
            descartarProximoTrecho = true;
        }

        private static long Ler(ProfilerRecorder gravador) => gravador.Valid ? gravador.LastValue : 0;

        private void OnApplicationPause(bool pausado)
        {
            // O tempo parado em segundo plano não é travada: descarta o quadro da volta.
            if (!pausado) voltouDaPausa = true;
            else Debug.Log("[Desempenho] pausa");
        }

        private void OnApplicationFocus(bool focado)
        {
            // Perder o foco sem pausar (notificação, janela do sistema) congela o jogo do mesmo jeito:
            // no celular deu um "quadro" de 7,7 s entre APP_CMD_LOST_FOCUS e GAINED_FOCUS. Não é travada do jogo.
            if (focado) voltouDaPausa = true;
            else Debug.Log("[Desempenho] sem foco");
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (voltouDaPausa)
            {
                voltouDaPausa = false;
                IgnorarTrechoAtual();
                return;
            }
            if (tempoAquecendo < Aquecimento)
            {
                tempoAquecendo += dt;
                if (tempoAquecendo >= Aquecimento)
                {
                    coletasNoInicio = System.GC.CollectionCount(0);
                    IgnorarTrechoAtual();
                    Debug.Log("[Desempenho] aquecimento terminado: medindo");
                }
                return;
            }

            tempoSessao += dt;
            amostrasTela.Registrar(dt);
            amostrasLog.Registrar(dt);
            long desenhos = Ler(gravadorDesenhos), lotes = Ler(gravadorLotes);
            long setPass = Ler(gravadorSetPass), triangulos = Ler(gravadorTriangulos);
            desenhoTela.Registrar(desenhos, lotes, setPass, triangulos);
            desenhoLog.Registrar(desenhos, lotes, setPass, triangulos);

            GerenciadorQualidade gerenciador = GerenciadorQualidade.Instancia;
            if (gerenciador != null && gerenciador.TrechosFechados != trechoLido)
            {
                trechoLido = gerenciador.TrechosFechados;
                if (descartarProximoTrecho) descartarProximoTrecho = false;
                else
                {
                    int q = gerenciador.QuadrosDoUltimoTrecho;
                    somaCpuLog += gerenciador.MediaCpuMs * q;
                    somaGpuLog += gerenciador.MediaGpuMs * q;
                    somaTrabalhoLog += gerenciador.MediaTrabalhoMs * q;
                    quadrosCpuLog += q;
                }
            }

            relogioSensores += dt;
            if (relogioSensores >= IntervaloSensores)
            {
                relogioSensores = 0f;
                LerSensores();
            }

            relogioTela += dt;
            if (relogioTela >= IntervaloTela)
            {
                relogioTela = 0f;
                AtualizarTela(amostrasTela.Fechar());
            }

            relogioLog += dt;
            if (relogioLog >= IntervaloLog)
            {
                relogioLog = 0f;
                EscreverLog(amostrasLog.Fechar());
            }
        }

        private void LerSensores()
        {
            estadoTermico = SensoresAndroid.EstadoTermico();
            folgaTermica = SensoresAndroid.FolgaTermica();
        }

        private void AtualizarTela(ResumoDesempenho r)
        {
            texto.Clear();
            texto.Append(Mathf.RoundToInt(r.fpsMedio)).Append(" fps · ");
            texto.Append(r.msMedio.ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms · pior ");
            texto.Append(Mathf.RoundToInt(r.msPior)).Append(" ms\n");
            texto.Append(Mathf.RoundToInt(Profiler.GetTotalAllocatedMemoryLong() / Megabyte)).Append(" MB · lixo ");
            texto.Append(System.GC.CollectionCount(0) - coletasNoInicio).Append(" · calor ");
            texto.Append(SensoresAndroid.NomeEstadoTermico(estadoTermico));
            if (folgaTermica >= 0f) texto.Append(' ').Append(folgaTermica.ToString("0.00", CultureInfo.InvariantCulture));
            GerenciadorQualidade qualidade = GerenciadorQualidade.Instancia;
            if (qualidade != null)
            {
                texto.Append('\n').Append(QualitySettings.names[QualitySettings.GetQualityLevel()]);
                texto.Append(' ').Append(qualidade.Escala.ToString("0.00", CultureInfo.InvariantCulture));
                texto.Append(" · cpu ").Append(qualidade.MediaCpuMs.ToString("0.0", CultureInfo.InvariantCulture));
                texto.Append(" · gpu ").Append(qualidade.MediaGpuMs.ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms");
            }
            texto.Append('\n');
            if (desenhoTela.TemDado)
            {
                texto.Append(Mathf.RoundToInt(desenhoTela.MediaDesenhos)).Append(" desenhos · ");
                texto.Append(Mathf.RoundToInt(desenhoTela.MediaLotes)).Append(" lotes · ");
                texto.Append(Mathf.RoundToInt(desenhoTela.MediaSetPass)).Append(" setpass · ");
                texto.Append(Mathf.RoundToInt(desenhoTela.MediaTriangulos / 1000f)).Append(" mil tri");
            }
            else texto.Append("desenhos: sem dado neste APK");
            desenhoTela.Zerar();
            rotulo.text = texto.ToString();
        }

        private void EscreverLog(ResumoDesempenho r)
        {
            int nivel = QualitySettings.GetQualityLevel();
            string[] nomes = QualitySettings.names;
            string qualidade = nivel >= 0 && nivel < nomes.Length ? nomes[nivel].Replace(' ', '_') : "?";
            GerenciadorQualidade gerenciador = GerenciadorQualidade.Instancia;
            float divisor = Mathf.Max(1, quadrosCpuLog);
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[Desempenho] t={0:0} fps_med={1:0.0} fps_min={2:0.0} ms_med={3:0.0} ms_pior={4:0.0} travadas={5} " +
                "mem_mb={6:0} mono_mb={7:0} gc={8} termico={9} folga={10:0.00} bateria_c={11:0.0} alvo_fps={12} qualidade={13} " +
                "quadros={14} seg={15:0.000} escala={16:0.00} cpu_ms={17:0.0} gpu_ms={18:0.0} trabalho_ms={19:0.0} " +
                "ms_1pct={20:0.0} desenhos={21:0} desenhos_max={22} lotes={23:0} setpass={24:0} tri_mil={25:0.0} tri_mil_max={26:0.0}",
                tempoSessao, r.fpsMedio, r.fpsMinimo, r.msMedio, r.msPior, r.travadas,
                Profiler.GetTotalAllocatedMemoryLong() / Megabyte, Profiler.GetMonoUsedSizeLong() / Megabyte,
                System.GC.CollectionCount(0) - coletasNoInicio, estadoTermico, folgaTermica,
                SensoresAndroid.TemperaturaBateria(), Application.targetFrameRate, qualidade,
                r.quadros, r.segundos,
                gerenciador != null ? gerenciador.Escala : 0f,
                somaCpuLog / divisor, somaGpuLog / divisor, somaTrabalhoLog / divisor,
                r.msPior1Porcento,
                desenhoLog.TemDado ? desenhoLog.MediaDesenhos : -1f, desenhoLog.TemDado ? desenhoLog.MaxDesenhos : -1,
                desenhoLog.TemDado ? desenhoLog.MediaLotes : -1f, desenhoLog.TemDado ? desenhoLog.MediaSetPass : -1f,
                desenhoLog.TemDado ? desenhoLog.MediaTriangulos / 1000f : -1f,
                desenhoLog.TemDado ? desenhoLog.MaxTriangulos / 1000f : -1f));
            desenhoLog.Zerar();
            somaCpuLog = somaGpuLog = somaTrabalhoLog = 0f;
            quadrosCpuLog = 0;
        }

        private void MontarTela()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // por cima de tudo
            var escala = gameObject.AddComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1920f, 1080f);
            escala.matchWidthOrHeight = 1f;

            // Fundo escuro para ler sobre o céu claro. Nada aqui recebe toque.
            var fundo = new GameObject("Fundo", typeof(RectTransform), typeof(Image));
            fundo.transform.SetParent(transform, false);
            var retFundo = (RectTransform)fundo.transform;
            retFundo.anchorMin = retFundo.anchorMax = retFundo.pivot = new Vector2(0.5f, 1f);
            retFundo.anchoredPosition = new Vector2(0f, -6f);
            retFundo.sizeDelta = new Vector2(640f, 120f);
            var imagem = fundo.GetComponent<Image>();
            imagem.color = new Color(0f, 0f, 0f, 0.45f);
            imagem.raycastTarget = false;

            var objetoTexto = new GameObject("Texto", typeof(RectTransform), typeof(Text));
            objetoTexto.transform.SetParent(fundo.transform, false);
            var retTexto = (RectTransform)objetoTexto.transform;
            retTexto.anchorMin = Vector2.zero;
            retTexto.anchorMax = Vector2.one;
            retTexto.offsetMin = retTexto.offsetMax = Vector2.zero;
            rotulo = objetoTexto.GetComponent<Text>();
            rotulo.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            rotulo.fontSize = 22;
            rotulo.alignment = TextAnchor.MiddleCenter;
            rotulo.color = Color.white;
            rotulo.raycastTarget = false;
            rotulo.text = "carregando...";
        }
    }
}
