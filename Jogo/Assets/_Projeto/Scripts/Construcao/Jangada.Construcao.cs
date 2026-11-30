using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Construção 3D na cena (V1-02). As regras são puras (<see cref="LogicaConstrucao3D"/>) e cada mudança é uma ação
    /// com o id da peça, pronta para o anfitrião validar no cooperativo. As peças não têm objeto nem colisor próprios:
    /// a jangada balança todo quadro e mover centenas de colisores seria caro. Andar e bloquear vêm da conta e o
    /// desenho vem do <see cref="CombinadorConstrucao3D"/>. Só a folha da porta é um objeto.
    /// </summary>
    public partial class Jangada
    {
        private readonly Dictionary<int, PortaConstruida> portas = new Dictionary<int, PortaConstruida>();
        private readonly List<int> caindo = new List<int>(64);
        private MapaConstrucao mapa;
        private CombinadorConstrucao3D combinador3D;

        /// <summary>Índice da construção (refeito ao trocar os dados).</summary>
        public MapaConstrucao Mapa => mapa ?? (mapa = new MapaConstrucao(dados));
        public CombinadorConstrucao3D Combinador3D => combinador3D;

        private void ReconstruirConstrucao()
        {
            mapa = new MapaConstrucao(dados);
            if (combinador3D == null && !TryGetComponent(out combinador3D))
                combinador3D = gameObject.AddComponent<CombinadorConstrucao3D>();
            combinador3D.LimparTudo();
            foreach (PortaConstruida porta in portas.Values) if (porta != null) Destroy(RaizDaPorta(porta));
            portas.Clear();
            foreach (PecaConstruida peca in dados.pecas) MostrarPeca(peca);
            combinador3D.RefazerAgora();
            ReconstruirDecoracoes();
        }

        private void MostrarPeca(PecaConstruida peca)
        {
            if (combinador3D != null) combinador3D.Registrar(peca);
            if (peca.tipo == TiposPeca.Porta) CriarPorta(peca);
        }

        // ---------- Ações (cada uma com o id da peça) ----------

        /// <summary>Coloca a peça se a regra deixar. Não cobra material (quem chama cobra antes).</summary>
        public PecaConstruida AdicionarPeca(in LugarPeca lugar)
        {
            if (LogicaConstrucao3D.Validar(Mapa, lugar) != MotivoConstrucao.Pode ||
                LogicaDecoracao.ConflitaComPeca(Mapa, BancoDecoracoes.Medidas, lugar)) return null;
            PecaConstruida peca = Mapa.Adicionar(lugar);
            MostrarPeca(peca);
            Partida.Instancia?.Eventos.AvisarConstruiu(peca.tipo);
            Mudou?.Invoke();
            return peca;
        }

        /// <summary>Quantas peças cairiam junto se esta saísse (para avisar antes).</summary>
        public int QuantasCaem(int id)
        {
            LogicaConstrucao3D.QuemCai(Mapa, id, caindo);
            return caindo.Count;
        }

        /// <summary>
        /// Tira a peça e tudo o que ela segurava, devolvendo 100% do material ao jogador. Estações e baús dos pisos
        /// que caem também voltam. Devolve quantas peças saíram.
        /// </summary>
        public int RemoverPeca(int id)
        {
            if (dados.Peca(id) == null) return 0;
            LogicaConstrucao3D.QuemCai(Mapa, id, caindo);
            caindo.Add(id);
            return DerrubarPecas(caindo);
        }

        private int DerrubarPecas(List<int> ids)
        {
            int total = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                PecaConstruida peca = Mapa.Remover(ids[i]);
                if (peca == null) continue;
                total++;
                combinador3D?.Remover(peca.id);
                if (portas.TryGetValue(peca.id, out PortaConstruida porta))
                {
                    portas.Remove(peca.id);
                    if (porta != null) Destroy(RaizDaPorta(porta));
                }
                DevolverCusto(peca);
                if (peca.tipo == TiposPeca.Piso) RemoverEstacao(new Vector2Int(peca.x, peca.z), peca.andar);
                Partida.Instancia?.Eventos.AvisarPecaDestruida(peca.tipo);
            }
            if (total > 0)
            {
                DerrubarDecoracoes();
                Mudou?.Invoke();
            }
            return total;
        }

        private static void DevolverCusto(PecaConstruida peca)
        {
            Partida partida = Partida.Instancia;
            PecaDefinicao definicao = BancoPecas.De(peca.tipo);
            if (partida == null || definicao == null) return;
            foreach (Ingrediente ingrediente in definicao.custo) partida.Inventario.Adicionar(ingrediente.id, ingrediente.quantidade);
        }

        public bool PintarPeca(int id, int cor)
        {
            PecaConstruida peca = dados.Peca(id);
            if (peca == null || cor < 0 || cor >= PaletaPintura.Quantidade || peca.cor == cor) return false;
            peca.cor = cor;
            combinador3D?.Repintar(id);
            return true;
        }

        private void AlternarPorta(PecaConstruida peca)
        {
            peca.aberta = !peca.aberta;
            if (portas.TryGetValue(peca.id, out PortaConstruida porta) && porta != null) porta.AtualizarEstado();
        }

        private void CriarPorta(PecaConstruida peca)
        {
            GameObject objeto = FabricaConstrucao.CriarModelo(TiposPeca.Porta, transform);
            objeto.name = "Porta " + peca.id;
            LogicaConstrucao3D.Centro(new LugarPeca(peca.tipo, peca.x, peca.andar, peca.z, peca.lado, peca.giro),
                out Vector3 posicao, out float giro);
            objeto.transform.SetLocalPositionAndRotation(posicao, Quaternion.Euler(0f, giro, 0f));
            Transform folha = objeto.transform.Find("Folha");
            if (folha == null)
            {
                Destroy(objeto);
                return;
            }
            // O batente já é desenhado pelo combinador e não precisa de colisor: fica só a folha.
            foreach (Renderer desenho in objeto.GetComponentsInChildren<Renderer>(true))
                if (!desenho.transform.IsChildOf(folha)) desenho.enabled = false;
            foreach (Collider colisor in objeto.GetComponentsInChildren<Collider>(true))
                if (!colisor.transform.IsChildOf(folha)) colisor.enabled = false;
            if (!folha.TryGetComponent(out PortaConstruida porta)) porta = folha.gameObject.AddComponent<PortaConstruida>();
            porta.Configurar(peca, AlternarPorta);
            portas[peca.id] = porta;
        }

        /// <summary>O objeto criado para a porta: o filho direto da jangada que contém a folha.</summary>
        private GameObject RaizDaPorta(PortaConstruida porta)
        {
            Transform t = porta.transform;
            while (t.parent != null && t.parent != transform) t = t.parent;
            return t.gameObject;
        }

        // ---------- Estações nos andares ----------

        public bool PodeColocarEstacao(Vector2Int celula, int andar = 0) =>
            LogicaConstrucao3D.ValidarEstacao(Mapa, celula.x, andar, celula.y) == MotivoConstrucao.Pode &&
            !LogicaDecoracao.OcupaCelula(Mapa, BancoDecoracoes.Medidas, celula.x, andar, celula.y);

        /// <summary>
        /// Tira a estação e a devolve para o jogador, com o que ela guardava (o conteúdo do baú e o da rede) e o que
        /// já estava pronto. Devolve false se não havia estação.
        /// </summary>
        public bool RemoverEstacao(Vector2Int celula, int andar)
        {
            DadosEstacao estacao = dados.Estacao(celula.x, andar, celula.y);
            if (estacao == null) return false;
            TirarEstacao(estacao);
            Partida partida = Partida.Instancia;
            if (partida != null)
            {
                if (estacao.Pronta) partida.Inventario.Adicionar(estacao.produzindo);
                foreach (PilhaItem pilha in estacao.guardado) partida.Inventario.Adicionar(pilha.id, pilha.quantidade);
                partida.Inventario.Adicionar(estacao.tipo);
            }
            Mudou?.Invoke();
            return true;
        }

        /// <summary>Parte comum de remover e destruir: dados, índice, objeto, âncora e conteúdo do baú.</summary>
        private void TirarEstacao(DadosEstacao estacao)
        {
            dados.estacoes.Remove(estacao);
            Mapa.AvisarEstacao(estacao.x, estacao.andar, estacao.z, false);
            if (BausDaJangada.EhBau(estacao.tipo)) Partida.Instancia?.DevolverConteudoDoBau(estacao);
            if (estacao.tipo == "ancora" && !TemAncora) Partida.Instancia?.Ancorar(false);
            Partida.Instancia?.Eventos.AvisarPecaDestruida(estacao.tipo);
            var chave = new Vector3Int(estacao.x, estacao.andar, estacao.z);
            if (!estacoes.TryGetValue(chave, out GameObject objeto)) return;
            Destroy(objeto);
            estacoes.Remove(chave);
        }

        /// <summary>Posição local do centro da célula no piso de um andar.</summary>
        public Vector3 PosicaoLocal(Vector2Int celula, int andar)
        {
            Vector3 local = PosicaoLocal(celula);
            local.y += andar * MedidasJangada.AlturaAndar;
            return local;
        }
    }
}
