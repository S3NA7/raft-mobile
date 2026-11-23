using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// A jangada como <see cref="IPlataforma"/> (E9). Mesmas regras de antes da E9: piso em y = 0 nas células
    /// ocupadas, paredes entre células e subida pela borda vinda da água (sem atravessar parede).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Jangada))]
    public class PlataformaJangada : MonoBehaviour, IPlataforma
    {
        public const string Id = "jangada";

        private Jangada jangada;
        private FlutuacaoJangada flutuacao;

        public string IdPlataforma => Id;
        public Transform Referencia => this != null ? transform : null;
        public int Prioridade => 0;
        public Vector3 Velocidade => flutuacao != null ? flutuacao.VelocidadeAtual : Vector3.zero;
        public Jangada Jangada => jangada;

        private void Awake() => Preparar();

        private void Preparar()
        {
            if (jangada == null) jangada = GetComponent<Jangada>();
            if (flutuacao == null) flutuacao = GetComponent<FlutuacaoJangada>();
        }

        private void OnEnable()
        {
            Preparar();
            RegistroPlataformas.Registrar(this);
        }

        private void OnDisable() => RegistroPlataformas.Remover(this);

        public bool PisoEm(Vector3 local, out float alturaLocal)
        {
            alturaLocal = 0f;
            return jangada != null && jangada.Ocupada(jangada.CelulaDaPosicaoLocal(local));
        }

        public bool Bloqueia(Vector3 localAtual, Vector3 passo)
        {
            if (jangada == null || passo.sqrMagnitude < 1e-8f || localAtual.y > 1.2f) return false; // pulando alto passa por cima
            const float raioCorpo = 0.25f;
            Vector3 direcao = passo.normalized;
            Vector2Int atual = jangada.CelulaDaPosicaoLocal(localAtual);
            Vector2Int destino = jangada.CelulaDaPosicaoLocal(localAtual + passo + direcao * raioCorpo);
            return destino != atual && jangada.ParedeEntre(atual, destino);
        }

        public bool PontoDeSubida(Vector3 mundo, out Vector3 destinoMundo)
        {
            destinoMundo = default;
            if (jangada == null || jangada.Dados == null) return false;

            Vector3 local = transform.InverseTransformPoint(mundo);
            if (local.y < -2.2f || local.y > 1.2f) return false; // mergulhado fundo ou acima: não "teleporta" ao convés
            Vector2Int maisPerto = default;
            float menorDistancia = float.MaxValue;
            foreach (Core.CelulaJangada celula in jangada.Dados.celulas)
            {
                var posicao = new Vector2Int(celula.x, celula.z);
                Vector3 centro = jangada.PosicaoLocal(posicao);
                float distancia = new Vector2(centro.x - local.x, centro.z - local.z).magnitude;
                if (distancia < menorDistancia)
                {
                    menorDistancia = distancia;
                    maisPerto = posicao;
                }
            }

            // Precisa estar encostado na borda (até ~1,2 m de distância da fundação).
            if (menorDistancia > jangada.TamanhoCelula * 0.5f + 1.2f) return false;

            // Não sobe atravessando parede.
            if (BordaFechada(jangada.CelulaDaPosicaoLocal(local), maisPerto)) return false;

            Vector3 alvo = jangada.PosicaoLocal(maisPerto);
            Vector3 deCentroParaJogador = new Vector3(local.x - alvo.x, 0f, local.z - alvo.z);
            float limite = jangada.TamanhoCelula * 0.35f;
            alvo += Vector3.ClampMagnitude(deCentroParaJogador, limite); // fica perto da borda onde subiu
            destinoMundo = transform.TransformPoint(alvo);
            return true;
        }

        /// <summary>
        /// Há parede entre a célula de água onde o jogador está e a fundação onde ele quer subir?
        /// Na quina (diagonal) ele pode subir por qualquer um dos dois lados, então só fecha se os dois tiverem parede.
        /// </summary>
        private bool BordaFechada(Vector2Int daAgua, Vector2Int fundacao)
        {
            Vector2Int d = fundacao - daAgua;
            int distancia = Mathf.Abs(d.x) + Mathf.Abs(d.y);
            if (distancia == 1) return jangada.ParedeEntre(daAgua, fundacao);
            if (distancia == 2 && d.x != 0 && d.y != 0)
            {
                bool ladoX = jangada.ParedeEntre(fundacao - new Vector2Int(d.x, 0), fundacao);
                bool ladoZ = jangada.ParedeEntre(fundacao - new Vector2Int(0, d.y), fundacao);
                return ladoX && ladoZ;
            }
            return false;
        }
    }
}
