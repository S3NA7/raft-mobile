using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Medidor de desempenho do APK de teste (símbolo JOGO_TESTE). Não existe no jogo final.
    ///
    /// - Na tela (topo, no meio): fps, ms por quadro, pior quadro, memória, coletas de lixo e aquecimento.
    /// - No logcat, a cada 10 s, uma linha "[Desempenho] chave=valor ..." que o
    ///   ferramentas\desempenho.ps1 lê para resumir a sessão.
    /// </summary>
    public class MedidorDesempenho : MonoBehaviour
    {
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

        private void OnApplicationPause(bool pausado)
        {
            // O tempo parado em segundo plano não é travada: descarta o quadro da volta.
            if (!pausado) voltouDaPausa = true;
            else Debug.Log("[Desempenho] pausa");
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (voltouDaPausa)
            {
                voltouDaPausa = false;
                return;
            }
            if (tempoAquecendo < Aquecimento)
            {
                tempoAquecendo += dt;
                if (tempoAquecendo >= Aquecimento)
                {
                    coletasNoInicio = System.GC.CollectionCount(0);
                    Debug.Log("[Desempenho] aquecimento terminado: medindo");
                }
                return;
            }

            tempoSessao += dt;
            amostrasTela.Registrar(dt);
            amostrasLog.Registrar(dt);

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
            rotulo.text = texto.ToString();
        }

        private void EscreverLog(ResumoDesempenho r)
        {
            int nivel = QualitySettings.GetQualityLevel();
            string[] nomes = QualitySettings.names;
            string qualidade = nivel >= 0 && nivel < nomes.Length ? nomes[nivel].Replace(' ', '_') : "?";
            GerenciadorQualidade gerenciador = GerenciadorQualidade.Instancia;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[Desempenho] t={0:0} fps_med={1:0.0} fps_min={2:0.0} ms_med={3:0.0} ms_pior={4:0.0} travadas={5} " +
                "mem_mb={6:0} mono_mb={7:0} gc={8} termico={9} folga={10:0.00} bateria_c={11:0.0} alvo_fps={12} qualidade={13} " +
                "quadros={14} seg={15:0.000} escala={16:0.00} cpu_ms={17:0.0} gpu_ms={18:0.0} trabalho_ms={19:0.0}",
                tempoSessao, r.fpsMedio, r.fpsMinimo, r.msMedio, r.msPior, r.travadas,
                Profiler.GetTotalAllocatedMemoryLong() / Megabyte, Profiler.GetMonoUsedSizeLong() / Megabyte,
                System.GC.CollectionCount(0) - coletasNoInicio, estadoTermico, folgaTermica,
                SensoresAndroid.TemperaturaBateria(), Application.targetFrameRate, qualidade,
                r.quadros, r.segundos,
                gerenciador != null ? gerenciador.Escala : 0f, gerenciador != null ? gerenciador.MediaCpuMs : 0f,
                gerenciador != null ? gerenciador.MediaGpuMs : 0f, gerenciador != null ? gerenciador.MediaTrabalhoMs : 0f));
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
            retFundo.sizeDelta = new Vector2(620f, 92f);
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
