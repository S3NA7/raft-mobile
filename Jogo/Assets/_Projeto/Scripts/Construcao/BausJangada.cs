using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Baús da jangada (V1-03). Cada baú usa direto a lista do save (<see cref="DadosEstacao.bau"/>). A cada 0,4 s
    /// atualiza quais estão perto do jogador (fabricar e construir usam o que há neles) e fecha a tela do baú aberto
    /// quando o jogador se afasta ou o baú some. Sem lixo depois de conhecer os baús.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Jangada))]
    public class BausJangada : MonoBehaviour
    {
        /// <summary>Até onde os materiais dos baús valem para fabricar e construir (plano: 6 a 8 m).</summary>
        public const float AlcanceFabricar = 7f;
        private const float AlcanceAberto = 4f;
        private const float Intervalo = 0.4f;

        private readonly Dictionary<DadosEstacao, RecipienteItens> recipientes = new Dictionary<DadosEstacao, RecipienteItens>();
        private readonly List<RecipienteItens> proximos = new List<RecipienteItens>(8);
        private Jangada jangada;
        private float relogio;

        private void Awake() => jangada = GetComponent<Jangada>();

        /// <summary>O recipiente do baú (sempre o mesmo objeto para a mesma estação).</summary>
        public RecipienteItens De(DadosEstacao estacao)
        {
            if (estacao == null || !BausDaJangada.EhBau(estacao.tipo)) return null;
            if (recipientes.TryGetValue(estacao, out RecipienteItens pronto)) return pronto;
            if (estacao.bau == null) estacao.bau = new List<EspacoItem>();
            var novo = new RecipienteItens(estacao.bau, BausDaJangada.Capacidade(estacao.tipo), RegrasItens.DoBanco);
            recipientes[estacao] = novo;
            return novo;
        }

        /// <summary>O baú saiu da jangada (destruído ou removido): nada fica guardado dele.</summary>
        public void Esquecer(DadosEstacao estacao)
        {
            if (estacao == null || !recipientes.TryGetValue(estacao, out RecipienteItens recipiente)) return;
            recipientes.Remove(estacao);
            Partida partida = Partida.Instancia;
            if (partida != null && partida.BauAberto == recipiente) partida.FecharBau();
            AtualizarProximos();
        }

        private void Update()
        {
            relogio -= Time.deltaTime;
            if (relogio > 0f) return;
            relogio = Intervalo;
            AtualizarProximos();
        }

        public void AtualizarProximos()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || jangada == null || jangada.Dados == null) return;
            proximos.Clear();
            bool abertoPerto = false;
            Vector3 jogador = jangada.transform.InverseTransformPoint(partida.PosicaoJogador);
            List<DadosEstacao> estacoes = jangada.Dados.estacoes;
            for (int i = 0; i < estacoes.Count; i++)
            {
                DadosEstacao estacao = estacoes[i];
                if (!BausDaJangada.EhBau(estacao.tipo)) continue;
                Vector3 lugar = jangada.PosicaoLocal(new Vector2Int(estacao.x, estacao.z));
                lugar.y = estacao.andar * MedidasJangada.AlturaAndar;
                float distancia2 = (lugar - jogador).sqrMagnitude;
                if (distancia2 > AlcanceFabricar * AlcanceFabricar) continue;
                RecipienteItens recipiente = De(estacao);
                proximos.Add(recipiente);
                if (recipiente == partida.BauAberto && distancia2 <= AlcanceAberto * AlcanceAberto) abertoPerto = true;
            }
            partida.Inventario.DefinirBausProximos(proximos);
            if (partida.BauAberto != null && !abertoPerto) partida.FecharBau();
        }
    }
}
