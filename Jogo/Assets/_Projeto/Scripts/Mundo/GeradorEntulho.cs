using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Coloca entulho (tábuas, plástico, folhas, barris) parado no mar à frente da jangada.
    /// Como a jangada é levada pela correnteza, ela vai passando pelo entulho.
    /// O que fica muito para trás é removido.
    /// </summary>
    public class GeradorEntulho : MonoBehaviour
    {
        [SerializeField] private Transform jangada;
        [SerializeField] private FlutuacaoJangada flutuacao;

        private static readonly string[] Ids = { "tabua", "plastico", "folha", "barril" };
        private static readonly float[] Pesos = { 0.36f, 0.28f, 0.26f, 0.10f };

        private float relogio;

        private void Start()
        {
            // Um pouco de entulho já perto no começo, para o jogador ter o que pescar.
            Balanceamento b = Balanceamento.Atual;
            for (int i = 0; i < 9; i++) Gerar(Random.Range(5f, b.distanciaEntulho));
        }

        private void Update()
        {
            Balanceamento b = Balanceamento.Atual;

            if (!flutuacao.Ancorada)
            {
                // Mais rápido (com vela), aparece entulho mais vezes.
                float rapidez = Mathf.Max(1f, flutuacao.VelocidadeAtual.magnitude / Mathf.Max(0.1f, b.velocidadeDeriva));
                relogio += Time.deltaTime * rapidez;
                if (relogio >= b.intervaloEntulho && ItemFlutuante.Todos.Count < b.maximoEntulho)
                {
                    relogio = 0f;
                    Gerar(b.distanciaEntulho);
                }
            }

            // Remove o que ficou para trás.
            Vector3 direcao = Partida.Instancia != null ? Partida.Instancia.DirecaoMovimento : Partida.DirecaoCorrente;
            for (int i = ItemFlutuante.Todos.Count - 1; i >= 0; i--)
            {
                ItemFlutuante item = ItemFlutuante.Todos[i];
                if (item.Preso || !item.Boiando) continue;
                Vector3 distancia = item.transform.position - jangada.position;
                distancia.y = 0f;
                if (Vector3.Dot(distancia, direcao) < -28f || distancia.magnitude > 80f) Destroy(item.gameObject);
            }
        }

        private void Gerar(float distanciaFrente)
        {
            Balanceamento b = Balanceamento.Atual;
            Vector3 frente = Partida.Instancia != null ? Partida.Instancia.DirecaoMovimento : Partida.DirecaoCorrente;
            Vector3 lado = new Vector3(-frente.z, 0f, frente.x);
            Vector3 posicao = jangada.position + frente * distanciaFrente + lado * Random.Range(-b.larguraEntulho, b.larguraEntulho);
            posicao.y = 0f;

            ItemDefinicao definicao = BancoItens.Item(Sortear());
            if (definicao == null) return;

            GameObject objeto = FabricaVisual.CriarItem(definicao, posicao);
            objeto.AddComponent<ItemFlutuante>().Configurar(definicao, 1);
        }

        private static string Sortear()
        {
            float valor = Random.value;
            for (int i = 0; i < Ids.Length; i++)
            {
                if (valor < Pesos[i]) return Ids[i];
                valor -= Pesos[i];
            }
            return Ids[0];
        }
    }
}
