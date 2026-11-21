using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Itens
{
    /// <summary>
    /// Catálogo de itens e receitas. Lê os assets de Resources/Itens e Resources/Receitas
    /// e completa com os padrões definidos aqui (assim itens novos funcionam mesmo antes
    /// de o menu "Jogo > Montar cena do jogo" gravar os assets editáveis).
    /// </summary>
    public static class BancoItens
    {
        private static Dictionary<string, ItemDefinicao> itens;
        private static List<ReceitaDefinicao> receitas;

        public static ItemDefinicao Item(string id)
        {
            Garantir();
            if (string.IsNullOrEmpty(id)) return null;
            itens.TryGetValue(id, out ItemDefinicao definicao);
            return definicao;
        }

        public static string Nome(string id)
        {
            ItemDefinicao definicao = Item(id);
            return definicao != null ? definicao.nome : id;
        }

        public static IReadOnlyList<ReceitaDefinicao> Receitas
        {
            get
            {
                Garantir();
                return receitas;
            }
        }

        private static void Garantir()
        {
            if (itens != null) return;

            itens = new Dictionary<string, ItemDefinicao>();
            foreach (ItemDefinicao d in Resources.LoadAll<ItemDefinicao>("Itens"))
            {
                if (d != null && !string.IsNullOrEmpty(d.id)) itens[d.id] = d;
            }
            foreach (ItemDefinicao d in CriarItensPadrao())
            {
                if (!itens.ContainsKey(d.id)) itens[d.id] = d;
            }

            receitas = new List<ReceitaDefinicao>();
            foreach (ReceitaDefinicao r in Resources.LoadAll<ReceitaDefinicao>("Receitas"))
            {
                if (r != null && !string.IsNullOrEmpty(r.resultado)) receitas.Add(r);
            }
            foreach (ReceitaDefinicao r in CriarReceitasPadrao())
            {
                if (!receitas.Exists(x => x.resultado == r.resultado)) receitas.Add(r);
            }
            receitas.Sort((a, b) => a.ordem.CompareTo(b.ordem));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            itens = null;
            receitas = null;
        }

        // ---------- Padrões ----------

        public static List<ItemDefinicao> CriarItensPadrao()
        {
            return new List<ItemDefinicao>
            {
                // Materiais
                NovoItem("tabua", "Tábua", new Color(0.72f, 0.50f, 0.30f), FormaItem.Tabua),
                NovoItem("folha", "Folha", new Color(0.35f, 0.70f, 0.25f), FormaItem.Folha),
                NovoItem("plastico", "Plástico", new Color(0.85f, 0.92f, 0.98f), FormaItem.Plastico),
                NovoItem("barril", "Barril", new Color(0.62f, 0.32f, 0.20f), FormaItem.Barril),
                NovoItem("corda", "Corda", new Color(0.88f, 0.78f, 0.52f), FormaItem.Corda),
                NovoItem("pedra", "Pedra", new Color(0.56f, 0.56f, 0.58f), FormaItem.Pedra),
                NovoItem("peca_motor", "Peça de motor", new Color(0.42f, 0.47f, 0.52f), FormaItem.PecaMotor),

                // Comida e bebida
                NovoItem("copo", "Copo vazio", new Color(0.92f, 0.92f, 0.92f), FormaItem.Copo),
                NovoItem("copo_agua", "Copo de água", new Color(0.50f, 0.80f, 1.00f), FormaItem.Copo, sede: 40f, sobra: "copo"),
                NovoItem("batata", "Batata crua", new Color(0.76f, 0.60f, 0.36f), FormaItem.Batata, fome: 6f),
                NovoItem("batata_assada", "Batata assada", new Color(0.92f, 0.62f, 0.25f), FormaItem.Batata, fome: 35f),
                NovoItem("peixe_cru", "Peixe cru", new Color(0.62f, 0.75f, 0.85f), FormaItem.Peixe, fome: 8f),
                NovoItem("peixe_assado", "Peixe assado", new Color(0.88f, 0.6f, 0.3f), FormaItem.Peixe, fome: 30f),
                NovoItem("carne_tubarao", "Carne de tubarão", new Color(0.85f, 0.45f, 0.45f), FormaItem.Carne, fome: 10f),
                NovoItem("carne_tubarao_assada", "Carne assada", new Color(0.7f, 0.38f, 0.2f), FormaItem.Carne, fome: 45f),
                NovoItem("coco", "Coco", new Color(0.55f, 0.38f, 0.22f), FormaItem.Coco, fome: 6f, sede: 18f),

                // Ferramentas
                NovoItem("lanca", "Lança", new Color(0.60f, 0.45f, 0.30f), FormaItem.Lanca),
                NovoItem("vara", "Vara de pesca", new Color(0.78f, 0.58f, 0.36f), FormaItem.Vara),

                // Estações (feitas na mochila, colocadas com Construir)
                NovoItem("purificador", "Purificador", new Color(0.70f, 0.76f, 0.82f), FormaItem.Estacao),
                NovoItem("grelha", "Grelha", new Color(0.36f, 0.36f, 0.40f), FormaItem.Estacao),
                NovoItem("rede", "Rede de coleta", new Color(0.85f, 0.78f, 0.6f), FormaItem.Estacao),
                NovoItem("horta", "Horta", new Color(0.45f, 0.65f, 0.3f), FormaItem.Estacao),
                NovoItem("vela", "Vela", new Color(0.95f, 0.92f, 0.85f), FormaItem.Estacao),
                NovoItem("cama", "Cama", new Color(0.75f, 0.55f, 0.35f), FormaItem.Estacao),
            };
        }

        public static List<ReceitaDefinicao> CriarReceitasPadrao()
        {
            return new List<ReceitaDefinicao>
            {
                NovaReceita("corda", 1, 1, new Ingrediente("folha", 2)),
                NovaReceita("copo", 1, 2, new Ingrediente("plastico", 2)),
                NovaReceita("vara", 1, 3, new Ingrediente("tabua", 3), new Ingrediente("corda", 3)),
                NovaReceita("lanca", 1, 4, new Ingrediente("tabua", 3), new Ingrediente("corda", 2)),
                NovaReceita("purificador", 1, 5, new Ingrediente("tabua", 4), new Ingrediente("plastico", 2), new Ingrediente("corda", 1)),
                NovaReceita("grelha", 1, 6, new Ingrediente("tabua", 5), new Ingrediente("corda", 1)),
                NovaReceita("rede", 1, 7, new Ingrediente("tabua", 2), new Ingrediente("corda", 4)),
                NovaReceita("horta", 1, 8, new Ingrediente("tabua", 4), new Ingrediente("folha", 3), new Ingrediente("corda", 1)),
                NovaReceita("vela", 1, 9, new Ingrediente("tabua", 6), new Ingrediente("corda", 4), new Ingrediente("folha", 4)),
                NovaReceita("cama", 1, 10, new Ingrediente("tabua", 5), new Ingrediente("folha", 6), new Ingrediente("corda", 2)),
            };
        }

        private static ItemDefinicao NovoItem(string id, string nome, Color cor, FormaItem forma,
            float fome = 0f, float sede = 0f, string sobra = "")
        {
            var item = ScriptableObject.CreateInstance<ItemDefinicao>();
            item.name = id;
            item.id = id;
            item.nome = nome;
            item.cor = cor;
            item.forma = forma;
            item.fome = fome;
            item.sede = sede;
            item.sobraAoUsar = sobra;
            return item;
        }

        private static ReceitaDefinicao NovaReceita(string resultado, int quantidade, int ordem, params Ingrediente[] ingredientes)
        {
            var receita = ScriptableObject.CreateInstance<ReceitaDefinicao>();
            receita.name = "receita_" + resultado;
            receita.resultado = resultado;
            receita.quantidade = quantidade;
            receita.ordem = ordem;
            receita.ingredientes = ingredientes;
            return receita;
        }
    }
}
