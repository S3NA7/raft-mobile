using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Manda para o shader do mar o que está na água perto de quem joga (P2-03 e P2-05):
    /// - os 12 entulhos boiando mais perto da câmera (anel de espuma em volta de cada um);
    /// - o centro e o raio da praia da ilha (água rasa mais clara e espuma na beira).
    /// A jangada é da <see cref="Jogo.Construcao.MascaraAguaJangada"/>. Sem lixo de memória por quadro.
    /// </summary>
    [DefaultExecutionOrder(110)] // LateUpdate depois da OrigemFlutuante (100) recentrar o mundo
    public class AguaGlobais : MonoBehaviour
    {
        public const int MaximoEntulhos = 12;

        [Tooltip("Raio da praia da ilha na linha d'água, em metros (o terreno do P5-01 tem ~10,8 m em média).")]
        [SerializeField] private float raioPraiaIlha = 10.8f; // raio médio da linha d'água do terreno do P5-01
        [Tooltip("Só entulhos até esta distância da câmera ganham espuma.")]
        [SerializeField] private float alcanceEntulhos = 45f;
        [Tooltip("Raio do anel de espuma de cada entulho, em metros.")]
        [SerializeField] private float raioEntulho = 0.35f;

        private static readonly int IdEntulhos = Shader.PropertyToID("_Entulhos");
        private static readonly int IdQuantidade = Shader.PropertyToID("_EntulhosQuantidade");
        private static readonly int IdIlha = Shader.PropertyToID("_IlhaPosicaoRaio");
        // M1-05: máscara da costa da ilha mais perto (contrato em MascaraCosta).
        private static readonly int IdMascaraTex = Shader.PropertyToID("_MascaraIlhaTex");
        private static readonly int IdMascaraBounds = Shader.PropertyToID("_MascaraIlhaBounds");
        private MascaraCosta mascaraComum;
        private MascaraCosta mascaraTematica;
        private string idTematicaCarregada;
        private bool procurouComum;

        private readonly Vector4[] entulhos = new Vector4[MaximoEntulhos];
        private readonly float[] distancias = new float[MaximoEntulhos];
        private Ilha ilha;

        private void Start()
        {
            ilha = FindAnyObjectByType<Ilha>();
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(IdQuantidade, 0f);
            Shader.SetGlobalVector(IdIlha, Vector4.zero);
            Shader.SetGlobalVector(IdMascaraBounds, Vector4.zero);
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera != null) EnviarEntulhos(camera.transform.position);

            // O mar recorta UMA ilha (GDD 0.1): a mais perto entre a comum e a temática carregada (E4).
            Vector4 escolhida = ilha != null && ilha.isActiveAndEnabled
                ? new Vector4(ilha.transform.position.x, 0f, ilha.transform.position.z, raioPraiaIlha)
                : Vector4.zero;
            if (!procurouComum) { procurouComum = true; mascaraComum = MascaraCosta.Carregar("comum"); }
            MascaraCosta mascara = escolhida.w > 0f ? mascaraComum : null;
            if (SistemaIlhas.IlhaCarregada(out Vector3 centro, out float raio))
            {
                Vector3 referencia = camera != null ? camera.transform.position : centro;
                float distTematica = (new Vector2(centro.x, centro.z) - new Vector2(referencia.x, referencia.z)).sqrMagnitude;
                float distComum = escolhida.w > 0f
                    ? (new Vector2(escolhida.x, escolhida.z) - new Vector2(referencia.x, referencia.z)).sqrMagnitude
                    : float.MaxValue;
                if (distTematica < distComum)
                {
                    escolhida = new Vector4(centro.x, 0f, centro.z, raio);
                    string id = SistemaIlhas.BiomaCarregadoId;
                    if (id != idTematicaCarregada) { idTematicaCarregada = id; mascaraTematica = MascaraCosta.Carregar(id); }
                    mascara = mascaraTematica;
                }
            }
            Shader.SetGlobalVector(IdIlha, escolhida);
            // A máscara anda junto com a ilha (a OrigemFlutuante move a raiz: o centro é lido todo quadro).
            if (mascara != null && mascara.textura != null)
            {
                Shader.SetGlobalTexture(IdMascaraTex, mascara.textura);
                Shader.SetGlobalVector(IdMascaraBounds, new Vector4(escolhida.x, escolhida.z, 0.5f / Mathf.Max(1f, mascara.meioLado), 1f));
            }
            else Shader.SetGlobalVector(IdMascaraBounds, Vector4.zero); // fallback: anel por raio de hoje
        }

        /// <summary>Escolhe os mais perto com inserção ordenada num vetor fixo (sem lista nova).</summary>
        private void EnviarEntulhos(Vector3 centro)
        {
            int quantidade = 0;
            float alcance2 = alcanceEntulhos * alcanceEntulhos;
            var todos = ItemFlutuante.Todos;
            for (int i = 0; i < todos.Count; i++)
            {
                ItemFlutuante item = todos[i];
                if (item.Preso || !item.Boiando) continue;
                Vector3 posicao = item.transform.position;
                float dx = posicao.x - centro.x, dz = posicao.z - centro.z;
                float d2 = dx * dx + dz * dz;
                if (d2 > alcance2) continue;
                if (quantidade == MaximoEntulhos && d2 >= distancias[MaximoEntulhos - 1]) continue;

                int j = quantidade < MaximoEntulhos ? quantidade++ : MaximoEntulhos - 1;
                while (j > 0 && distancias[j - 1] > d2)
                {
                    distancias[j] = distancias[j - 1];
                    entulhos[j] = entulhos[j - 1];
                    j--;
                }
                distancias[j] = d2;
                entulhos[j] = new Vector4(posicao.x, posicao.y, posicao.z, raioEntulho);
            }
            for (int i = quantidade; i < MaximoEntulhos; i++) entulhos[i] = Vector4.zero;
            Shader.SetGlobalVectorArray(IdEntulhos, entulhos);
            Shader.SetGlobalFloat(IdQuantidade, quantidade);
        }
    }
}
