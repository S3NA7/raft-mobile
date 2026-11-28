using Jogo.Core;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Dia e noite (P1-01 a P1-04): gira o sol e a lua e aplica a paleta da hora (<see cref="PaletaCeu"/>)
    /// no céu (shader Jogo/Ceu, por variáveis globais), na luz, no ambiente em degradê, na neblina
    /// (sempre da cor do horizonte, para o mar emendar no céu) e na cor da água.
    /// À noite a mesma luz direcional vira o luar, vindo da lua.
    /// A hora fica no save (EstadoJogo.horaDoDia).
    /// </summary>
    [DefaultExecutionOrder(90)] // depois do EmbaixoDagua (80): a neblina usa o "submerso" deste quadro
    public class CicloDia : MonoBehaviour
    {
        [SerializeField] private Light sol;
        [SerializeField] private Camera cameraPrincipal;
        [Tooltip("Material do céu (shader Jogo/Ceu).")]
        [SerializeField] private Material materialCeu;
        [Tooltip("Desenho das cáusticas (luz da água no fundo), usado pelo shader Jogo/Toon.")]
        [SerializeField] private Texture2D texturaCausticas;
        [SerializeField, Range(0f, 2f)] private float forcaCausticas = 0.8f;

        [Header("Neblina (cor do horizonte)")]
        [SerializeField] private float neblinaInicio = 60f;
        [SerializeField] private float neblinaFim = 190f;

        [Header("Embaixo d'água (P2-07)")]
        [SerializeField] private float neblinaSubmersaFim = 30f;
        [Tooltip("A cada metro de profundidade a água escurece este tanto (até 60%).")]
        [SerializeField] private float escurecerPorMetro = 0.04f;

        [Header("Sol")]
        [Tooltip("Inclinação do caminho do sol: ao meio-dia ele fica a 90° menos isto de altura.")]
        [SerializeField, Range(5f, 40f)] private float inclinacaoSol = 15f;
        [Tooltip("Para onde o sol nasce (graus em volta do eixo vertical).")]
        [SerializeField] private float rumoDoSol = -35f;

        [Header("Céu")]
        [SerializeField] private float tamanhoSol = 0.045f;
        [Tooltip("Vento das nuvens: xy = camada grande, zw = camada pequena (uv por segundo).")]
        [SerializeField] private Vector4 ventoNuvens = new Vector4(0.004f, 0.0015f, 0.009f, 0.0035f);

        /// <summary>Tempestade de 0 a 1 e clarão do relâmpago de 0 a 1 (quem controla é o <see cref="Tempestade"/>).</summary>
        public static float IntensidadeTempestade { get; set; }
        public static float Relampago { get; set; }

        /// <summary>As cores da hora atual (outros sistemas, como a água, podem ler).</summary>
        public static MomentoDoDia Atual { get; private set; }

        /// <summary>De noite (dá para dormir)?</summary>
        public static bool EhNoite(float hora) => hora < 0.22f || hora > 0.78f;

        private static readonly int IdCeuTopo = Shader.PropertyToID("_CeuTopo");
        private static readonly int IdCeuMeio = Shader.PropertyToID("_CeuMeio");
        private static readonly int IdCeuHorizonte = Shader.PropertyToID("_CeuHorizonte");
        private static readonly int IdSolDirecao = Shader.PropertyToID("_SolDirecao");
        private static readonly int IdSolCor = Shader.PropertyToID("_SolCor");
        private static readonly int IdSolBrilhoCor = Shader.PropertyToID("_SolBrilhoCor");
        private static readonly int IdSolTamanho = Shader.PropertyToID("_SolTamanho");
        private static readonly int IdSolBrilho = Shader.PropertyToID("_SolBrilho");
        private static readonly int IdLuaDirecao = Shader.PropertyToID("_LuaDirecao");
        private static readonly int IdLuaCor = Shader.PropertyToID("_LuaCor");
        private static readonly int IdLuaVisivel = Shader.PropertyToID("_LuaVisivel");
        private static readonly int IdEstrelas = Shader.PropertyToID("_EstrelasIntensidade");
        private static readonly int IdNuvemClara = Shader.PropertyToID("_NuvemClara");
        private static readonly int IdNuvemSombra = Shader.PropertyToID("_NuvemSombra");
        private static readonly int IdNuvemCobertura = Shader.PropertyToID("_NuvemCobertura");
        private static readonly int IdNuvemDeslocamento = Shader.PropertyToID("_NuvemDeslocamento");
        private static readonly int IdRelampago = Shader.PropertyToID("_Relampago");
        private static readonly int IdAguaRasa = Shader.PropertyToID("_AguaRasa");
        private static readonly int IdAguaFunda = Shader.PropertyToID("_AguaFunda");
        private static readonly int IdHorizonte = Shader.PropertyToID("_HorizonteCor");
        private static readonly int IdAguaSubmersa = Shader.PropertyToID("_AguaSubmersaCor");

        private static readonly Color CorLua = new Color(0.86f, 0.9f, 1f);

        /// <summary>
        /// A paleta é escrita em sRGB (como no plano). O projeto trabalha em cor linear e o
        /// Shader.SetGlobalColor NÃO converte (o Material.SetColor e o RenderSettings convertem);
        /// sem isto as cores do céu e da água chegavam ao shader claras e lavadas (achado em 22/11).
        /// </summary>
        private static Color Cor(Color srgb) => QualitySettings.activeColorSpace == ColorSpace.Linear ? srgb.linear : srgb;

        // Deslocamento das nuvens somado aqui (vento × tempo de cada quadro): o vento pode mudar
        // (tempestade) sem as nuvens darem salto. xy = camada grande, zw = camada pequena.
        private Vector4 deslocamentoNuvens;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            // Sem recarga de domínio (editor), os estáticos ficariam da partida anterior.
            IntensidadeTempestade = 0f;
            Relampago = 0f;
            Atual = default;
        }

        private void Awake()
        {
            if (sol == null) sol = GetComponent<Light>();
            if (materialCeu != null) RenderSettings.skybox = materialCeu;
            if (texturaCausticas != null) Shader.SetGlobalTexture("_TexturaCausticas", texturaCausticas);
            Shader.SetGlobalFloat("_CausticasForca", texturaCausticas != null ? forcaCausticas : 0f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            // Já aplica uma vez: céu e mar não ficam pretos antes do primeiro Update.
            Partida partida = Partida.Instancia;
            Aplicar(partida != null ? partida.Estado.horaDoDia : 0.5f);
            // Recalcula a luz ambiente com as cores novas (a cena pode ter vindo com a de outra hora).
            DynamicGI.UpdateEnvironment();
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            if (cameraPrincipal == null) cameraPrincipal = Camera.main;

            EstadoJogo estado = partida.Estado;
            float duracao = Mathf.Max(1f, Balanceamento.Atual.duracaoDiaMinutos * 60f);
            estado.horaDoDia = Mathf.Repeat(estado.horaDoDia + Time.deltaTime / duracao, 1f);
            Aplicar(estado.horaDoDia);
        }

        private void Aplicar(float hora)
        {
            // Ângulo do sol: 0° no amanhecer (hora 0,25), 90° ao meio-dia, 180° no pôr do sol.
            // O sol anda num círculo inclinado (como fora do equador): ao meio-dia fica a 90° - inclinação
            // de altura, nunca a pino. Com a luz exatamente vertical a sombra do URP degenerava e deixava
            // tudo "na sombra" ao meio-dia (prints marrons, achado em 22/11).
            float angulo = (hora - 0.25f) * 360f * Mathf.Deg2Rad;
            Vector3 leste = Quaternion.Euler(0f, rumoDoSol, 0f) * Vector3.right;
            Vector3 meioDia = Quaternion.Euler(0f, rumoDoSol, 0f) * (Quaternion.Euler(inclinacaoSol, 0f, 0f) * Vector3.up);
            Vector3 paraOSol = (leste * Mathf.Cos(angulo) + meioDia * Mathf.Sin(angulo)).normalized;
            Vector3 paraALua = -paraOSol; // a lua fica exatamente do lado oposto
            Quaternion rotacaoSol = Quaternion.LookRotation(-paraOSol);
            Quaternion rotacaoLua = Quaternion.LookRotation(-paraALua);
            float altura = paraOSol.y; // -0,97 (meia-noite) a 0,97 (meio-dia)
            float claridade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.3f, altura));

            MomentoDoDia m = PaletaCeu.ComTempestade(PaletaCeu.Avaliar(hora), IntensidadeTempestade, claridade);
            Atual = m;

            // Céu.
            Shader.SetGlobalColor(IdCeuTopo, Cor(m.ceuTopo));
            Shader.SetGlobalColor(IdCeuMeio, Cor(m.ceuMeio));
            // E4: perto de uma ilha temática o horizonte inteiro (céu, mar e neblina) puxa para o bioma,
            // escurecido à noite pela claridade (revisão do Antigravity: sem emenda entre céu e neblina).
            Color horizonteBioma = m.ceuHorizonte;
            if (cameraPrincipal != null && !EmbaixoDagua.Submerso &&
                SistemaIlhas.MisturaAmbiente(cameraPrincipal.transform.position, out Color corDoBioma, out float fatorDoBioma))
                horizonteBioma = Color.Lerp(m.ceuHorizonte, corDoBioma * Mathf.Lerp(0.35f, 1f, claridade), fatorDoBioma);
            // M1-11: o clarão também entra no horizonte do céu e da água, não só na neblina.
            // Uma única cor sRGB de origem evita a emenda durante o relâmpago e perto dos biomas.
            Color horizonte = Color.Lerp(horizonteBioma, Color.white, Relampago * 0.35f);
            Color horizonteShader = Cor(horizonte);
            Shader.SetGlobalColor(IdCeuHorizonte, horizonteShader);
            Shader.SetGlobalColor(IdHorizonte, horizonteShader);
            Shader.SetGlobalVector(IdSolDirecao, paraOSol);
            Shader.SetGlobalColor(IdSolCor, Cor(m.solDisco) * 2.2f); // passa do limiar do bloom: só o disco brilha
            Shader.SetGlobalColor(IdSolBrilhoCor, Cor(m.solBrilhoCor));
            Shader.SetGlobalFloat(IdSolTamanho, tamanhoSol);
            Shader.SetGlobalFloat(IdSolBrilho, m.solBrilho * (1f - IntensidadeTempestade));
            Shader.SetGlobalVector(IdLuaDirecao, paraALua);
            Shader.SetGlobalColor(IdLuaCor, Cor(CorLua));
            Shader.SetGlobalFloat(IdLuaVisivel, Mathf.Clamp01(m.estrelas * 1.5f));
            Shader.SetGlobalFloat(IdEstrelas, m.estrelas);
            Shader.SetGlobalColor(IdNuvemClara, Cor(m.nuvemClara));
            Shader.SetGlobalColor(IdNuvemSombra, Cor(m.nuvemSombra));
            Shader.SetGlobalFloat(IdNuvemCobertura, m.nuvemCobertura);
            Vector4 vento = ventoNuvens * (1f + IntensidadeTempestade * 2f);
            deslocamentoNuvens += vento * Time.deltaTime;
            deslocamentoNuvens = new Vector4(Mathf.Repeat(deslocamentoNuvens.x, 1f), Mathf.Repeat(deslocamentoNuvens.y, 1f),
                Mathf.Repeat(deslocamentoNuvens.z, 1f), Mathf.Repeat(deslocamentoNuvens.w, 1f)); // a textura repete a cada 1
            Shader.SetGlobalVector(IdNuvemDeslocamento, deslocamentoNuvens);
            Shader.SetGlobalFloat(IdRelampago, Relampago);
            Shader.SetGlobalColor(IdAguaRasa, Cor(m.aguaRasa));
            Shader.SetGlobalColor(IdAguaFunda, Cor(m.aguaFunda));
            // Cor da água vista por dentro: entre a funda e a rasa da hora (já escura de noite).
            Color submersa = Color.Lerp(m.aguaFunda, m.aguaRasa, 0.6f);
            Shader.SetGlobalColor(IdAguaSubmersa, Cor(submersa));

            // Neblina: a cor do horizonte, para o mar sumir no céu sem linha.
            if (EmbaixoDagua.Submerso)
            {
                // Embaixo d'água: neblina turquesa curta, mais escura quanto mais fundo.
                float escuro = Mathf.Clamp(EmbaixoDagua.Profundidade * escurecerPorMetro, 0f, 0.6f);
                Color neblina = Color.Lerp(submersa, m.aguaFunda * 0.6f, escuro);
                neblina.a = 1f;
                RenderSettings.fogColor = neblina;
                RenderSettings.fogStartDistance = 0f;
                RenderSettings.fogEndDistance = neblinaSubmersaFim;
            }
            else
            {
                RenderSettings.fogColor = horizonte; // inclui a mistura do bioma (mesma cor do horizonte do céu)
                RenderSettings.fogStartDistance = neblinaInicio;
                RenderSettings.fogEndDistance = neblinaFim;
            }
            if (cameraPrincipal != null)
            {
                cameraPrincipal.backgroundColor = horizonte; // reserva, se o céu faltar
                if (materialCeu != null && cameraPrincipal.clearFlags != CameraClearFlags.Skybox)
                    cameraPrincipal.clearFlags = CameraClearFlags.Skybox;
            }

            // Luz ambiente em degradê (céu, horizonte e chão).
            float clarao = Relampago * 0.6f;
            RenderSettings.ambientSkyColor = m.ambienteCeu + new Color(clarao, clarao, clarao * 1.1f);
            RenderSettings.ambientEquatorColor = m.ambienteHorizonte + new Color(clarao, clarao, clarao * 1.1f) * 0.6f;
            RenderSettings.ambientGroundColor = m.ambienteChao;

            if (sol == null) return;
            if (altura >= 0f)
            {
                // Sol: chega a zero no horizonte, igual à lua, para a troca não dar salto.
                sol.transform.rotation = rotacaoSol;
                sol.color = m.luzCor;
                sol.intensity = m.luzIntensidade * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.12f, altura));
            }
            else
            {
                // Lua: do lado oposto do céu, com a cor de luar da paleta.
                sol.transform.rotation = rotacaoLua;
                sol.color = m.luzCor;
                sol.intensity = m.luzIntensidade * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.12f, -altura));
            }
            sol.intensity += Relampago * 1.5f;
        }
    }
}
