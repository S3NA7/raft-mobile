using Jogo.Qualidade;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Mundo
{
    /// <summary>A8: um lote de feixes e um sistema de partículas. Nenhum recurso é criado por quadro.</summary>
    [DisallowMultipleComponent]
    public sealed class AmbienteSubmerso : MonoBehaviour
    {
        [SerializeField] private ConfiguracaoAmbienteSubmerso configuracao;
        private bool configuracaoCriada;
        private Mesh malha;
        private Material materialFeixes, materialPoeira;
        private MeshRenderer feixes;
        private ParticleSystem particulas;
        private ParticleSystemRenderer desenhoParticulas;
        private Transform suporteFeixes;
        private int perfilAnterior = -1;
        private bool ativo;
        private readonly int idDetalhado = Shader.PropertyToID("_AmbienteSubmersoDetalhado");
        private readonly int idQuantidade = Shader.PropertyToID("_QuantidadeFeixes");

        public int LimiteParticulas => particulas != null ? particulas.main.maxParticles : 0;
        public bool Ativo => ativo;

        private void Awake()
        {
            if (configuracao == null)
            {
                configuracao = ScriptableObject.CreateInstance<ConfiguracaoAmbienteSubmerso>();
                configuracao.hideFlags = HideFlags.DontSave;
                configuracaoCriada = true;
            }
            CriarFeixes();
            CriarParticulas();
        }

        private GameObject CriarFilho(string nome)
        {
            var objeto = new GameObject(nome) { hideFlags = HideFlags.DontSave, layer = 8 };
            objeto.transform.SetParent(transform, false);
            return objeto;
        }

        private void ConfigurarDesenho(Renderer desenho)
        {
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.lightProbeUsage = LightProbeUsage.Off;
            desenho.reflectionProbeUsage = ReflectionProbeUsage.Off;
            desenho.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            desenho.enabled = false;
        }

        private void CriarFeixes()
        {
            Shader shader = Shader.Find("Jogo/FeixesSubmersos");
            if (shader == null) return;
            materialFeixes = new Material(shader) { hideFlags = HideFlags.DontSave };
            materialFeixes.SetFloat("_Comprimento", configuracao.comprimentoFeixes);
            materialFeixes.SetFloat("_Intensidade", configuracao.intensidadeFeixes);
            var vertices = new Vector3[12];
            var uv = new Vector2[12];
            var indices = new int[18];
            for (int i = 0; i < 3; i++)
            {
                for (int canto = 0; canto < 4; canto++)
                {
                    float x = (canto & 1) == 0 ? 0f : 1f;
                    float y = canto < 2 ? 0f : 1f;
                    vertices[i * 4 + canto] = new Vector3(x - 0.5f, y, i);
                    uv[i * 4 + canto] = new Vector2(x, y);
                }
                int v = i * 4, t = i * 6;
                indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
                indices[t + 3] = v + 2; indices[t + 4] = v + 3; indices[t + 5] = v + 1;
            }
            malha = new Mesh { name = "A8 três faixas de luz", hideFlags = HideFlags.DontSave };
            malha.vertices = vertices;
            malha.uv = uv;
            malha.triangles = indices;
            // O vértice desloca as faixas na direção do sol; AABB cobre todo esse deslocamento.
            malha.bounds = new Bounds(Vector3.zero, Vector3.one * 48f);
            malha.UploadMeshData(true);
            GameObject objeto = CriarFilho("Feixes submersos A8");
            suporteFeixes = objeto.transform;
            objeto.AddComponent<MeshFilter>().sharedMesh = malha;
            feixes = objeto.AddComponent<MeshRenderer>();
            feixes.sharedMaterial = materialFeixes;
            ConfigurarDesenho(feixes);
        }

        private void CriarParticulas()
        {
            Shader shader = Shader.Find("Jogo/PoeiraSubmersa");
            if (shader == null) return;
            materialPoeira = new Material(shader) { hideFlags = HideFlags.DontSave };
            GameObject objeto = CriarFilho("Poeira e microbolhas A8");
            particulas = objeto.AddComponent<ParticleSystem>();
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var principal = particulas.main;
            principal.playOnAwake = false;
            principal.loop = true;
            principal.prewarm = true;
            principal.duration = 6f;
            principal.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            principal.startSpeed = 0f;
            principal.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.055f);
            principal.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.65f, 0.9f, 0.92f, 0.16f), new Color(0.85f, 1f, 1f, 0.32f));
            principal.maxParticles = configuracao.maximoParticulasAlto;
            // Espaço local acompanha a câmera e a origem flutuante sem guardar posições de mundo.
            principal.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emissao = particulas.emission;
            emissao.rateOverTime = configuracao.particulasPorSegundo;
            var forma = particulas.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(5f, 4f, 5f);
            var velocidade = particulas.velocityOverLifetime;
            velocidade.enabled = true;
            velocidade.space = ParticleSystemSimulationSpace.Local;
            // Os três eixos no MESMO modo (dois valores): misturar modos dá erro a cada Play e a velocidade não vale.
            velocidade.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            velocidade.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            velocidade.y = new ParticleSystem.MinMaxCurve(0.025f, 0.14f);
            var cor = particulas.colorOverLifetime;
            cor.enabled = true;
            var gradiente = new Gradient();
            gradiente.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f),
                    new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            cor.color = gradiente;
            desenhoParticulas = objeto.GetComponent<ParticleSystemRenderer>();
            desenhoParticulas.renderMode = ParticleSystemRenderMode.Billboard;
            desenhoParticulas.maxParticleSize = 0.012f;
            desenhoParticulas.sharedMaterial = materialPoeira;
            ConfigurarDesenho(desenhoParticulas);
            // Ler os limites-base só depois da configuração. O gerenciador também o atualiza.
            if (!objeto.TryGetComponent(out ParticulasPorPerfil _)) objeto.AddComponent<ParticulasPorPerfil>();
        }

        public void Atualizar(Camera camera, bool submerso, int perfil)
        {
            bool detalhado = isActiveAndEnabled && perfil > 0;
            Shader.SetGlobalFloat(idDetalhado, detalhado ? 1f : 0f);
            if (perfilAnterior != perfil)
            {
                perfilAnterior = perfil;
                if (materialFeixes != null) materialFeixes.SetFloat(idQuantidade, perfil >= 2 ? 3f : 2f);
                if (particulas != null)
                {
                    float fator = perfil >= 2 ? 1f : 0.5f;
                    var principal = particulas.main;
                    principal.maxParticles = Mathf.CeilToInt(configuracao.maximoParticulasAlto * fator);
                    var emissao = particulas.emission;
                    emissao.rateOverTime = configuracao.particulasPorSegundo * fator;
                }
            }
            ativo = detalhado && submerso && camera != null;
            if (feixes != null) feixes.enabled = ativo;
            if (desenhoParticulas != null) desenhoParticulas.enabled = ativo;
            if (particulas != null)
            {
                if (ativo && !particulas.isPlaying) particulas.Play();
                else if (!ativo && particulas.isPlaying)
                    particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (camera == null) return;
            Vector3 posicao = camera.transform.position;
            if (suporteFeixes != null) suporteFeixes.SetPositionAndRotation(posicao, Quaternion.identity);
            if (particulas != null)
                particulas.transform.SetPositionAndRotation(posicao, Quaternion.identity);
        }

        public void PrepararCamera(Camera camera, bool principal)
        {
            if (feixes != null) feixes.enabled = principal && ativo;
            if (desenhoParticulas != null) desenhoParticulas.enabled = principal && ativo;
        }

        private void OnDisable()
        {
            ativo = false;
            perfilAnterior = -1;
            Shader.SetGlobalFloat(idDetalhado, 0f);
            if (feixes != null) feixes.enabled = false;
            if (desenhoParticulas != null) desenhoParticulas.enabled = false;
            if (particulas != null) particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Liberar(Object recurso)
        {
            if (recurso == null) return;
            if (Application.isPlaying) Destroy(recurso);
            else DestroyImmediate(recurso);
        }

        private void OnDestroy()
        {
            if (suporteFeixes != null) Liberar(suporteFeixes.gameObject);
            if (particulas != null) Liberar(particulas.gameObject);
            Liberar(malha);
            Liberar(materialFeixes);
            Liberar(materialPoeira);
            if (configuracaoCriada) Liberar(configuracao);
        }
    }
}
