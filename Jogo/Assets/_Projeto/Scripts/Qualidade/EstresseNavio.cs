using System.Collections;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Inimigos.Piratas;
using Jogo.Jogador;
using Jogo.Progressao;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// M0-04: mantém encontros reais de navio no APK -EstresseNavio 1|2.
    /// A CenaEstresse já monta a jangada e desliga o save do jogador.
    /// </summary>
    [DefaultExecutionOrder(-100)] // depois da entrada (-150), antes do jogador (50)
    public sealed class EstresseNavio : MonoBehaviour
    {
#if ESTRESSE_NAVIO_T2
        public static readonly int Tier = 2;
#elif ESTRESSE_NAVIO_T1
        public static readonly int Tier = 1;
#else
        public static readonly int Tier = 0;
#endif
        private Partida partida;
        private DiretorEncontros diretor;
        private NavioPirata navio;
        private bool preparado;
        private int quantidadeNavios;

        private IEnumerator Start()
        {
            if (Tier == 0) yield break;

            // A Partida termina de posicionar e ativar o jogador depois do primeiro quadro.
            float espera = 10f;
            while (espera > 0f)
            {
                partida = Partida.Instancia;
                diretor = DiretorEncontros.Instancia;
                if (partida != null && partida.Estado != null && partida.Jangada != null &&
                    partida.Jogador != null && ((JogadorControle)partida.Jogador).enabled && diretor != null &&
                    SistemaProgressao.Instancia != null) break;
                espera -= Time.deltaTime;
                yield return null;
            }
            if (espera <= 0f)
            {
                Debug.LogError("[EstresseNavio] faltou inicializar a partida, jangada, jogador, diretor ou progressão.");
                yield break;
            }

            partida.Invencivel = true;
            SistemaProgressao progressao = SistemaProgressao.Instancia;
            int nivelMinimo = Tier == 2 ? 11 : 6;
            for (int i = 0; i < 40 && progressao.Nivel < nivelMinimo; i++)
                progressao.GanharXP("estresse", Mathf.Max(1, progressao.XPProximoNivel - progressao.XP));
            if (progressao.Nivel < nivelMinimo)
            {
                Debug.LogError($"[EstresseNavio] não consegui liberar o tier {Tier} no nível {nivelMinimo}.");
                yield break;
            }

            // Sem deriva: mantém a distância de combate durante toda a coleta no celular.
            if (partida.Flutuacao != null) partida.Flutuacao.Ancorada = true;
            VoltarParaJangada();
            preparado = true;
            var intervalo = new WaitForSeconds(5f); // reaproveitado em todos os encontros

            while (partida != null && diretor != null)
            {
                diretor.ForcarNavioAgora(Tier);
                navio = diretor.NavioAtivo;
                if (navio == null || navio.Tier != Tier)
                {
                    Debug.LogError($"[EstresseNavio] não surgiu o tier {Tier}; confira o prefab Resources/Piratas/NavioPirata_T{Tier}.");
                    yield break;
                }
                quantidadeNavios++;
                Debug.Log($"[EstresseNavio] tier {Tier}: navio {quantidadeNavios} em combate");

                // Só observa: aproximação, circulação, tiros e avisos usam o comportamento normal.
                while (navio != null && navio.isActiveAndEnabled && !navio.Encerrado &&
                    navio.EstadoAtual != EstadoNavio.Rendido && navio.EstadoAtual != EstadoNavio.Abordavel &&
                    navio.EstadoAtual != EstadoNavio.Afundando && navio.EstadoAtual != EstadoNavio.Removido)
                    yield return null;

                yield return intervalo;
                if (navio != null)
                {
                    // O diretor só lança quando o anterior sumiu. Desativar cancela os avisos pelo
                    // OnDisable do navio; destruir libera sua referência Unity no quadro seguinte.
                    // Não esperamos os quatro minutos de saque de um navio rendido nesta medição.
                    navio.gameObject.SetActive(false);
                    Destroy(navio.gameObject);
                    yield return null;
                }
                navio = null;
            }
        }

        private void Update()
        {
            if (!preparado || partida == null || partida.Jogador == null) return;
            Entrada.Mover = Vector2.zero;
            Entrada.Pular = Entrada.PularSegurando = false;
            if (!partida.Jogador.NaJangada) VoltarParaJangada();

            // Acompanha o navio para que a medição inclua seu desenho enquanto ele circula.
            if (navio == null || !navio.isActiveAndEnabled) return;
            Vector3 direcao = navio.transform.position - partida.Jogador.transform.position;
            float rumo = Mathf.Atan2(direcao.x, direcao.z) * Mathf.Rad2Deg;
            Entrada.Olhar = new Vector2(Mathf.DeltaAngle(partida.Jogador.Yaw, rumo), ((JogadorControle)partida.Jogador).Pitch);
        }

        private void VoltarParaJangada()
        {
            var jangada = partida.Jangada;
            if (jangada == null || jangada.QuantidadeFundacoes == 0) return;
            Vector2Int celula = Vector2Int.zero;
            if (!jangada.Ocupada(celula))
            {
                CelulaJangada primeira = jangada.Dados.celulas[0];
                celula = new Vector2Int(primeira.x, primeira.z);
            }
            partida.Jogador.Teleportar(jangada.PosicaoMundo(celula) + jangada.transform.up * 0.15f,
                partida.Jogador.Yaw);
        }
    }
}
