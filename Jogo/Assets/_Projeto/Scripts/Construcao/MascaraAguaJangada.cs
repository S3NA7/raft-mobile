using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Conta para o shader do mar onde está a jangada (P2-05):
    /// - uma textura pequena (1 texel por célula): R = célula ocupada (ali a água não é desenhada,
    ///   assim as ondas não cobrem o convés) e G = a mesma máscara borrada (anel de espuma em volta);
    /// - a matriz que leva uma posição do mundo para o uv dessa textura (a jangada anda e gira);
    /// - o centro, o tamanho e a velocidade da jangada (rastro de espuma quando ela anda).
    /// A textura só é refeita quando a jangada muda (Jangada.Mudou). Sem lixo de memória por quadro.
    /// </summary>
    [RequireComponent(typeof(Jangada))]
    [DefaultExecutionOrder(110)] // LateUpdate depois da OrigemFlutuante (100) recentrar o mundo
    public class MascaraAguaJangada : MonoBehaviour
    {
        private const int Margem = 2; // células vazias em volta (o clamp da textura não pode "esticar" a jangada)

        private static readonly int IdMascara = Shader.PropertyToID("_JangadaMascara");
        private static readonly int IdMundoParaMascara = Shader.PropertyToID("_JangadaMundoParaMascara");
        private static readonly int IdAtiva = Shader.PropertyToID("_JangadaAtiva");
        private static readonly int IdVelocidade = Shader.PropertyToID("_JangadaVelocidade");
        private static readonly int IdCentro = Shader.PropertyToID("_JangadaCentro");

        private Jangada jangada;
        private FlutuacaoJangada flutuacao;
        private Texture2D mascara;
        private Color32[] pixels;
        private int minimoX, minimoZ, largura, altura;
        private bool suja = true;

        private void Awake()
        {
            jangada = GetComponent<Jangada>();
            flutuacao = GetComponent<FlutuacaoJangada>();
        }

        private void OnEnable()
        {
            jangada.Mudou += MarcarSuja;
            suja = true;
        }

        private void OnDisable()
        {
            jangada.Mudou -= MarcarSuja;
            Shader.SetGlobalFloat(IdAtiva, 0f);
        }

        private void OnDestroy()
        {
            if (mascara != null) Destroy(mascara);
        }

        private byte[] ocupada;

        private void MarcarSuja() => suja = true;

        private void LateUpdate()
        {
            if (suja) Refazer();
            if (mascara == null)
            {
                Shader.SetGlobalFloat(IdAtiva, 0f);
                return;
            }

            // Mundo -> local da jangada -> uv da máscara (u = x, v = z).
            float t = jangada.TamanhoCelula;
            var paraUv = new Matrix4x4(
                new Vector4(1f / (largura * t), 0f, 0f, 0f),
                new Vector4(0f, 0f, 0f, 0f),
                new Vector4(0f, 1f / (altura * t), 0f, 0f),
                new Vector4(-(float)minimoX / largura, -(float)minimoZ / altura, 0f, 1f));
            Shader.SetGlobalMatrix(IdMundoParaMascara, paraUv * transform.worldToLocalMatrix);
            Shader.SetGlobalFloat(IdAtiva, 1f);

            Vector3 centro = jangada.CentroMundo;
            Rect limites = jangada.Limites;
            Shader.SetGlobalVector(IdCentro, new Vector4(centro.x, centro.y, centro.z, Mathf.Max(limites.width, limites.height) * 0.5f));
            Vector3 velocidade = flutuacao != null ? flutuacao.VelocidadeAtual : Vector3.zero;
            velocidade.y = 0f;
            Shader.SetGlobalVector(IdVelocidade, new Vector4(velocidade.x, 0f, velocidade.z, velocidade.magnitude));
        }

        /// <summary>Refaz a textura com as células atuais (só quando a jangada muda).</summary>
        private void Refazer()
        {
            suja = false;
            var celulas = jangada.Dados.celulas;
            if (celulas.Count == 0)
            {
                if (mascara != null) Destroy(mascara);
                mascara = null;
                return;
            }

            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            for (int i = 0; i < celulas.Count; i++)
            {
                minX = Mathf.Min(minX, celulas[i].x);
                maxX = Mathf.Max(maxX, celulas[i].x);
                minZ = Mathf.Min(minZ, celulas[i].z);
                maxZ = Mathf.Max(maxZ, celulas[i].z);
            }
            minimoX = minX - Margem;
            minimoZ = minZ - Margem;
            int novaLargura = maxX - minX + 1 + Margem * 2;
            int novaAltura = maxZ - minZ + 1 + Margem * 2;

            if (mascara == null || novaLargura != largura || novaAltura != altura)
            {
                if (mascara != null) Destroy(mascara);
                largura = novaLargura;
                altura = novaAltura;
                mascara = new Texture2D(largura, altura, TextureFormat.RGBA32, false, true)
                {
                    name = "Máscara da água (jangada)",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                pixels = new Color32[largura * altura];
                ocupada = new byte[largura * altura];
            }

            // R: ocupada ou não.
            System.Array.Clear(ocupada, 0, ocupada.Length); // reaproveitado: a jangada avisa a cada peça e a cada móvel
            for (int i = 0; i < celulas.Count; i++)
            {
                int x = celulas[i].x - minimoX;
                int z = celulas[i].z - minimoZ;
                ocupada[z * largura + x] = 255;
            }

            // G: média 3x3 (a espuma passa ~1 célula para fora da borda, macia).
            for (int z = 0; z < altura; z++)
            {
                for (int x = 0; x < largura; x++)
                {
                    int soma = 0;
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int vx = x + dx, vz = z + dz;
                            if (vx >= 0 && vx < largura && vz >= 0 && vz < altura) soma += ocupada[vz * largura + vx];
                        }
                    }
                    pixels[z * largura + x] = new Color32(ocupada[z * largura + x], (byte)(soma / 9), 0, 255);
                }
            }
            mascara.SetPixels32(pixels);
            mascara.Apply(false);
            Shader.SetGlobalTexture(IdMascara, mascara);
        }
    }
}
