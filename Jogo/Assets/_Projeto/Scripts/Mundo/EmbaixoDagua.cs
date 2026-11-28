using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Jogo.Mundo
{
    /// <summary>
    /// Embaixo d'água (P2-07 + M1-12):
    /// - descobre se a câmera está abaixo da superfície (onda no ponto da câmera) e liga o modo submerso
    ///   (neblina do <see cref="CicloDia"/>, partículas em suspensão e raios de sol);
    /// - envia globais leves de profundidade da câmera e refração (ativa só quando o perfil URP atual
    ///   tem Opaque Texture ligado — perfil Alto);
    /// - mantém dois quads leves fora da hierarquia da câmera (para não interferir no FotografoVistas):
    ///   1) FundoSubmerso (no plano distante, ZTest LEqual): preenche o abismo azul-petróleo atrás da água
    ///      semitransparente em mar aberto e abaixo da linha d'água na tela;
    ///   2) LinhaDagua (no plano próximo, ligado só quando a câmera está perto/dentro da água): desenha o
    ///      menisco ondulante pela fórmula das ondas e a lente submersa, funcionando no Alto e no Baixo.
    /// Sem lixo de memória por quadro.
    /// </summary>
    [DefaultExecutionOrder(80)] // depois do jogador mover a câmera (50) e antes do CicloDia (90)
    public class EmbaixoDagua : MonoBehaviour
    {
        private const float FolgaPlanoProximo = 0.015f;
        private const float FracaoPlanoFundo = 0.99f;
        private const float MargemEscalaQuad = 1.25f;
        private const float LimiteAtivarLinhaDagua = -1.35f;

        /// <summary>A câmera está embaixo d'água neste quadro?</summary>
        public static bool Submerso { get; private set; }

        /// <summary>Quantos metros a câmera está abaixo da superfície (0 fora d'água).</summary>
        public static float Profundidade { get; private set; }

        [Tooltip("Partículas em suspensão (presas à câmera), ligadas só embaixo d'água.")]
        [SerializeField] private ParticleSystem particulas;
        [Tooltip("Raios de sol descendo da superfície (P2-07), ligados só embaixo d'água.")]
        [SerializeField] private GameObject raios;
        [Tooltip("Shader opcional do fundo abissal/submerso (M1-12). Se vazio, busca 'Jogo/FundoSubmerso'.")]
        [SerializeField] private Shader shaderFundoSubmerso;
        [Tooltip("Shader opcional da linha d'água na tela (M1-12). Se vazio, busca 'Jogo/LinhaDagua'.")]
        [SerializeField] private Shader shaderLinhaDagua;

        private static readonly int IdSubmerso = Shader.PropertyToID("_Submerso");
        private static readonly int IdCameraProfundidadeAgua = Shader.PropertyToID("_CameraProfundidadeAgua");
        private static readonly int IdFundoFatorProximo = Shader.PropertyToID("_FundoFatorProximo");
        private static readonly int IdLinhaDaguaAlturaNear = Shader.PropertyToID("_LinhaDaguaAlturaNear");
        private static readonly int IdAguaUsarRefracao = Shader.PropertyToID("_AguaUsarRefracao");

        private Mesh malhaQuad;
        private Material materialFundo;
        private Material materialLinha;
        private Transform transformFundo;
        private Transform transformLinha;
        private MeshRenderer rendererFundo;
        private MeshRenderer rendererLinha;
        private bool efeitosProntos;
        private int perfilQualidadeChecado = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            Submerso = false;
            Profundidade = 0f;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += AntesDeRenderizarCamera;
            perfilQualidadeChecado = -1;
            GarantirEfeitos();
            AtualizarFlagRefracao();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= AntesDeRenderizarCamera;
            if (particulas != null) particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (raios != null) raios.SetActive(false);
            if (rendererFundo != null) rendererFundo.enabled = false;
            if (rendererLinha != null) rendererLinha.enabled = false;
            Submerso = false;
            Profundidade = 0f;
            Shader.SetGlobalFloat(IdSubmerso, 0f);
            Shader.SetGlobalFloat(IdCameraProfundidadeAgua, -10f);
            Shader.SetGlobalFloat(IdAguaUsarRefracao, 0f);
        }

        private void OnDestroy()
        {
            if (materialFundo != null) Destroy(materialFundo);
            if (materialLinha != null) Destroy(materialLinha);
            if (malhaQuad != null) Destroy(malhaQuad);
        }

        private void Update()
        {
            Camera camera = Camera.main;
            Ondas ondas = Ondas.Instancia;
            bool submerso = false;
            float profundidade = -10f;
            if (camera != null && ondas != null)
            {
                Vector3 posicao = camera.transform.position;
                // Uma folga de 5 cm: rente à superfície ainda conta como fora (sem piscar).
                profundidade = ondas.AlturaEm(posicao) - posicao.y;
                submerso = profundidade > 0.05f;
            }
            Submerso = submerso;
            Profundidade = submerso ? profundidade : 0f;
            Shader.SetGlobalFloat(IdSubmerso, submerso ? 1f : 0f);
            Shader.SetGlobalFloat(IdCameraProfundidadeAgua, profundidade);
            AtualizarFlagRefracao();

            if (raios != null)
            {
                if (raios.activeSelf != submerso) raios.SetActive(submerso);
                // Os raios descem da superfície logo acima da câmera.
                if (submerso && camera != null)
                {
                    Vector3 c = camera.transform.position;
                    raios.transform.position = new Vector3(c.x, c.y + profundidade, c.z);
                }
            }

            if (particulas == null) return;
            if (submerso && !particulas.isPlaying) particulas.Play();
            else if (!submerso && particulas.isPlaying) particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>
        /// Sincroniza os quads imediatamente antes da renderização da câmera principal (incluindo
        /// capturas do FotografoVistas) e os esconde de outras câmeras (sonda de reflexo, UI, SceneView).
        /// </summary>
        private void AntesDeRenderizarCamera(ScriptableRenderContext contexto, Camera cam)
        {
            if (!efeitosProntos) return;

            bool ehPrincipal = cam != null && cam.cameraType == CameraType.Game && cam == Camera.main;
            if (!ehPrincipal)
            {
                if (rendererFundo != null) rendererFundo.enabled = false;
                if (rendererLinha != null) rendererLinha.enabled = false;
                return;
            }

            Ondas ondas = Ondas.Instancia;
            Transform tCam = cam.transform;
            Vector3 posCam = tCam.position;
            Quaternion rotCam = tCam.rotation;
            Vector3 frenteCam = tCam.forward;

            float profundidadeAtual = ondas != null ? ondas.AlturaEm(posCam) - posCam.y : -10f;
            Shader.SetGlobalFloat(IdCameraProfundidadeAgua, profundidadeAtual);
            AtualizarFlagRefracao();

            float distProximo = Mathf.Max(cam.nearClipPlane + FolgaPlanoProximo, 0.02f);
            float distFundo = Mathf.Max(cam.farClipPlane * FracaoPlanoFundo, distProximo + 1f);
            float tanMeioFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            // Garante cobertura total até em proporções 21:9 (2520x1080) e RenderTextures do FotografoVistas.
            float aspecto = Mathf.Max(cam.aspect, 2.5f);

            float alturaNearExata = 2f * distProximo * tanMeioFov;
            Shader.SetGlobalFloat(IdFundoFatorProximo, distProximo / distFundo);
            Shader.SetGlobalFloat(IdLinhaDaguaAlturaNear, alturaNearExata);

            if (rendererFundo != null)
            {
                float hFundo = 2f * distFundo * tanMeioFov * MargemEscalaQuad;
                float wFundo = hFundo * aspecto;
                transformFundo.SetPositionAndRotation(posCam + frenteCam * distFundo, rotCam);
                transformFundo.localScale = new Vector3(wFundo, hFundo, 1f);
                rendererFundo.enabled = true;
            }

            if (rendererLinha != null)
            {
                bool mostrarLinha = profundidadeAtual > LimiteAtivarLinhaDagua;
                if (mostrarLinha)
                {
                    float hNear = alturaNearExata * MargemEscalaQuad;
                    float wNear = hNear * aspecto;
                    transformLinha.SetPositionAndRotation(posCam + frenteCam * distProximo, rotCam);
                    transformLinha.localScale = new Vector3(wNear, hNear, 1f);
                }
                rendererLinha.enabled = mostrarLinha;
            }
        }

        private void AtualizarFlagRefracao()
        {
            int nivel = QualitySettings.GetQualityLevel();
            if (nivel == perfilQualidadeChecado) return;
            perfilQualidadeChecado = nivel;

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool usarRefracao = urp != null && urp.supportsCameraOpaqueTexture;
            Shader.SetGlobalFloat(IdAguaUsarRefracao, usarRefracao ? 1f : 0f);
        }

        private void GarantirEfeitos()
        {
            if (efeitosProntos) return;

            Shader shFundo = shaderFundoSubmerso != null ? shaderFundoSubmerso : Shader.Find("Jogo/FundoSubmerso");
            Shader shLinha = shaderLinhaDagua != null ? shaderLinhaDagua : Shader.Find("Jogo/LinhaDagua");
            if (shFundo == null && shLinha == null) return;

            malhaQuad = CriarMalhaQuad();

            if (shFundo != null)
            {
                materialFundo = new Material(shFundo) { hideFlags = HideFlags.DontSave };
                CriarQuadFilho("FundoSubmerso (M1-12)", materialFundo, out transformFundo, out rendererFundo);
            }
            if (shLinha != null)
            {
                materialLinha = new Material(shLinha) { hideFlags = HideFlags.DontSave };
                CriarQuadFilho("LinhaDagua (M1-12)", materialLinha, out transformLinha, out rendererLinha);
            }
            efeitosProntos = true;
        }

        private void CriarQuadFilho(string nome, Material material, out Transform tFilho, out MeshRenderer rend)
        {
            var obj = new GameObject(nome) { hideFlags = HideFlags.DontSave };
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = malhaQuad;
            rend = obj.AddComponent<MeshRenderer>();
            rend.sharedMaterial = material;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.lightProbeUsage = LightProbeUsage.Off;
            rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
            rend.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            rend.enabled = false;
            tFilho = obj.transform;
        }

        private static Mesh CriarMalhaQuad()
        {
            var m = new Mesh { name = "QuadTelaAgua", hideFlags = HideFlags.DontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
            };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            return m;
        }
    }
}
