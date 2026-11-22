using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Mundo
{
    /// <summary>
    /// Cria a malha (grade de triângulos) do mar e mantém ela embaixo da câmera,
    /// para o oceano parecer infinito. O movimento das ondas é feito no shader.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(110)] // acompanha a câmera já na posição depois do recentro (OrigemFlutuante = 100)
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class OceanoMalha : MonoBehaviour
    {
        [Tooltip("Largura do pedaço de mar, em metros. A neblina esconde a borda.")]
        [SerializeField, Min(10f)] private float tamanho = 400f;

        [Tooltip("Quantos quadradinhos por lado. Mais = ondas mais suaves, porém mais pesado no celular.")]
        [SerializeField, Range(16, 240)] private int resolucao = 160;

        [Tooltip("Tamanho do quadradinho perto da câmera, em metros (P2-04: denso perto, leve longe).")]
        [SerializeField, Range(0.2f, 4f)] private float passoPerto = 0.6f;

        [Tooltip("O que o mar acompanha. Se ficar vazio, usa a câmera principal.")]
        [SerializeField] private Transform alvo;

        private Mesh malha;

        private void OnEnable()
        {
            if (malha == null) CriarMalha();
        }

        private void OnDisable()
        {
            if (malha == null) return;
            if (Application.isPlaying) Destroy(malha);
            else DestroyImmediate(malha);
            malha = null;
        }

        private void OnValidate()
        {
            // Recria a malha se o tamanho ou a resolução mudarem no Inspector.
            if (malha != null && isActiveAndEnabled)
            {
                OnDisable();
                CriarMalha();
            }
        }

        private void LateUpdate()
        {
            Transform seguir = alvo;
            if (seguir == null && Camera.main != null) seguir = Camera.main.transform;
            if (seguir == null) return;

            // Anda de "quadradinho em quadradinho" (do miolo) para os vértices perto não ficarem tremendo.
            float passo = passoPerto;
            float x = Mathf.Round(seguir.position.x / passo) * passo;
            float z = Mathf.Round(seguir.position.z / passo) * passo;
            transform.position = new Vector3(x, 0f, z);
        }

        private void CriarMalha()
        {
            int lado = resolucao + 1;
            var vertices = new Vector3[lado * lado];
            var triangulos = new int[resolucao * resolucao * 6];
            float metade = tamanho * 0.5f;

            // Grade "esticada" (P2-04): a mesma grade regular, mas com as linhas mais juntas no meio e
            // mais afastadas na borda (x = metade * (a·u + (1-a)·u³), u de -1 a 1). Uma malha só, sem
            // degraus entre anéis (nada de rachadura). "a" sai do passo desejado perto da câmera.
            float a = Mathf.Clamp01(passoPerto * resolucao / tamanho);
            var posicoes = new float[lado];
            for (int i = 0; i < lado; i++)
            {
                float u = -1f + 2f * i / resolucao;
                posicoes[i] = metade * (a * u + (1f - a) * u * u * u);
            }

            for (int z = 0; z < lado; z++)
            {
                for (int x = 0; x < lado; x++)
                {
                    vertices[z * lado + x] = new Vector3(posicoes[x], 0f, posicoes[z]);
                }
            }

            int t = 0;
            for (int z = 0; z < resolucao; z++)
            {
                for (int x = 0; x < resolucao; x++)
                {
                    int i = z * lado + x;
                    triangulos[t++] = i;
                    triangulos[t++] = i + lado;
                    triangulos[t++] = i + 1;
                    triangulos[t++] = i + 1;
                    triangulos[t++] = i + lado;
                    triangulos[t++] = i + lado + 1;
                }
            }

            malha = new Mesh { name = "Malha do Oceano", hideFlags = HideFlags.DontSave };
            if (vertices.Length > 65000) malha.indexFormat = IndexFormat.UInt32;
            malha.vertices = vertices;
            malha.triangles = triangulos;
            // As normais são calculadas no shader. Os limites ficam mais altos para
            // a malha não sumir da tela quando as ondas sobem.
            malha.bounds = new Bounds(Vector3.zero, new Vector3(tamanho, 10f, tamanho));

            GetComponent<MeshFilter>().sharedMesh = malha;
        }
    }
}
