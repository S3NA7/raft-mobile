using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Mundo
{
    /// <summary>
    /// A8: oito gotas em uma única malha pequena, por até 3 segundos após um mergulho confirmado.
    /// Baixo: desligado. Médio: quatro gotas. Alto: oito + distorção no passe já existente do mar.
    /// Recursos criados uma vez; nenhuma textura, cópia de tela ou alocação durante a animação.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GotasLente : MonoBehaviour
    {
        [SerializeField] private ConfiguracaoAmbienteSubmerso configuracao;
        private bool configuracaoCriada;
        private static readonly int IdForca = Shader.PropertyToID("_GotasLenteForca");
        private static readonly int IdTempo = Shader.PropertyToID("_GotasLenteTempo");
        private static readonly int IdQuantidade = Shader.PropertyToID("_GotasLenteQuantidade");
        private Mesh malha;
        private Material material;
        private MeshRenderer desenho;
        private Transform suporte;
        private EstadoGotasLente estado;

        public float Forca { get; private set; }

        private void Awake()
        {
            if (configuracao == null)
            {
                configuracao = ScriptableObject.CreateInstance<ConfiguracaoAmbienteSubmerso>();
                configuracao.hideFlags = HideFlags.DontSave;
                configuracaoCriada = true;
            }
            Shader shader = Shader.Find("Jogo/GotasLente");
            if (shader == null)
            {
                Debug.LogWarning("GotasLente: inclua Jogo/GotasLente nos shaders do build.", this);
                return;
            }
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            malha = CriarMalha();
            var objeto = new GameObject("Gotas na lente (A3)") { hideFlags = HideFlags.DontSave };
            suporte = objeto.transform;
            suporte.SetParent(transform, false);
            objeto.AddComponent<MeshFilter>().sharedMesh = malha;
            desenho = objeto.AddComponent<MeshRenderer>();
            desenho.sharedMaterial = material;
            desenho.shadowCastingMode = ShadowCastingMode.Off;
            desenho.receiveShadows = false;
            desenho.lightProbeUsage = LightProbeUsage.Off;
            desenho.reflectionProbeUsage = ReflectionProbeUsage.Off;
            desenho.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            desenho.enabled = false;
        }

        /// <summary>Chamado uma vez por quadro pelo EmbaixoDagua; profundidade positiva = dentro da água.</summary>
        public void Atualizar(float profundidade, float deltaTempo, int perfil,
            bool lenteInteiraSubmersa = false, bool podeMergulhar = false)
        {
            if (!isActiveAndEnabled || perfil <= 0)
            {
                Limpar();
                return;
            }
            if (configuracao == null) return;
            Forca = estado.Atualizar(profundidade, lenteInteiraSubmersa, podeMergulhar,
                deltaTempo, configuracao.duracaoGotas, configuracao.profundidadeConfirmarMergulho,
                configuracao.tempoConfirmarMergulho);
            float fracao = Mathf.Sqrt(Forca);
            Shader.SetGlobalFloat(IdForca, Forca);
            Shader.SetGlobalFloat(IdTempo, 1f - fracao);
            Shader.SetGlobalFloat(IdQuantidade, perfil >= 2 ? 8f : 4f);
            if (desenho != null && Forca <= 0f) desenho.enabled = false;
        }

        /// <summary>Segue a câmera da foto também, sem pendurar renderizadores na hierarquia da mão.</summary>
        public void PrepararCamera(Camera camera, bool principal)
        {
            if (desenho == null) return;
            bool mostrar = isActiveAndEnabled && principal && camera != null && Forca > 0f;
            desenho.enabled = mostrar;
            if (!mostrar) return;
            Transform t = camera.transform;
            float distancia = camera.nearClipPlane + 0.01f;
            float altura = 2f * distancia * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            suporte.SetPositionAndRotation(t.position + t.forward * distancia, t.rotation);
            Vector3 escala = Vector3.one;
            escala.x = altura * camera.aspect;
            escala.y = altura;
            suporte.localScale = escala;
        }

        public void Limpar()
        {
            estado.Limpar();
            Forca = 0f;
            if (desenho != null) desenho.enabled = false;
            Shader.SetGlobalFloat(IdForca, 0f);
        }

        private void OnDisable() => Limpar();

        private void OnDestroy()
        {
            // Também permite os testes de ciclo de vida no EditMode.
            if (Application.isPlaying)
            {
                if (suporte != null) Destroy(suporte.gameObject);
                if (material != null) Destroy(material);
                if (malha != null) Destroy(malha);
                if (configuracaoCriada && configuracao != null) Destroy(configuracao);
            }
            else
            {
                if (suporte != null) DestroyImmediate(suporte.gameObject);
                if (material != null) DestroyImmediate(material);
                if (malha != null) DestroyImmediate(malha);
                if (configuracaoCriada && configuracao != null) DestroyImmediate(configuracao);
            }
        }

        private static Mesh CriarMalha()
        {
            // Centros fixos fora da mira; não altera Random do mundo.
            Vector2[] centros =
            {
                new Vector2(-0.32f, 0.24f), new Vector2(0.29f, 0.18f),
                new Vector2(-0.21f, -0.22f), new Vector2(0.36f, -0.13f),
                new Vector2(0.12f, 0.32f), new Vector2(-0.42f, -0.04f),
                new Vector2(0.22f, -0.34f), new Vector2(-0.08f, 0.38f),
            };
            var vertices = new Vector3[32];
            var uv = new Vector2[32];
            var dados = new Vector2[32];
            var indices = new int[48];
            for (int i = 0; i < centros.Length; i++)
            {
                float tamanho = 0.75f + (i % 3) * 0.18f;
                for (int canto = 0; canto < 4; canto++)
                {
                    float x = (canto & 1) == 0 ? -1f : 1f;
                    float y = canto < 2 ? -1f : 1f;
                    int v = i * 4 + canto;
                    vertices[v] = new Vector3(centros[i].x + x * 0.009f * tamanho,
                        centros[i].y + y * 0.024f * tamanho, 0f);
                    uv[v] = new Vector2(x, y);
                    dados[v] = new Vector2(i, tamanho);
                }
                int indice = i * 6;
                int primeiro = i * 4;
                indices[indice] = primeiro;
                indices[indice + 1] = primeiro + 2;
                indices[indice + 2] = primeiro + 1;
                indices[indice + 3] = primeiro + 2;
                indices[indice + 4] = primeiro + 3;
                indices[indice + 5] = primeiro + 1;
            }
            var resultado = new Mesh { name = "Oito gotas da lente", hideFlags = HideFlags.DontSave };
            resultado.vertices = vertices;
            resultado.uv = uv;
            resultado.uv2 = dados;
            resultado.triangles = indices;
            resultado.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1.2f, 0.1f));
            resultado.UploadMeshData(true);
            return resultado;
        }
    }
}
