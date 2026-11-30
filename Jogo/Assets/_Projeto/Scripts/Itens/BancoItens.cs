using System.Collections.Generic;
using Jogo.Core;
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
        private static string[] equipaveis;
        public static string[] Equipaveis { get { Garantir(); return equipaveis; } }
        private static readonly Dictionary<string, string> nomes = new Dictionary<string, string>();
        private static int versaoNomes = -1;

        public static ItemDefinicao Item(string id)
        {
            Garantir();
            if (string.IsNullOrEmpty(id)) return null;
            itens.TryGetValue(id, out ItemDefinicao definicao);
            return definicao;
        }

        public static string Nome(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            if (versaoNomes != Textos.Versao)
            {
                nomes.Clear();
                versaoNomes = Textos.Versao;
            }
            if (nomes.TryGetValue(id, out string nome)) return nome;
            ItemDefinicao definicao = Item(id);
            if (!Textos.Tentar("item." + id, out nome))
                nome = definicao != null ? definicao.nome : id;
            nomes[id] = nome;
            return nome;
        }

        public static IReadOnlyList<ReceitaDefinicao> Receitas
        {
            get
            {
                Garantir();
                return receitas;
            }
        }

        /// <summary>A receita que produz este item, ou null.</summary>
        public static ReceitaDefinicao ReceitaDe(string resultado)
        {
            Garantir();
            for (int i = 0; i < receitas.Count; i++) if (receitas[i].resultado == resultado) return receitas[i];
            return null;
        }

        private static void Garantir()
        {
            if (itens != null) return;

            itens = new Dictionary<string, ItemDefinicao>();
            foreach (ItemDefinicao d in Resources.LoadAll<ItemDefinicao>("Itens"))
            {
                if (d != null && !string.IsNullOrEmpty(d.id)) itens[d.id] = Object.Instantiate(d);
            }
            foreach (ItemDefinicao d in CriarItensPadrao())
            {
                if (!itens.ContainsKey(d.id)) itens[d.id] = d;
            }

            var ferramentas = new List<ItemDefinicao>();
            foreach (var item in itens.Values)
            {
                MigracaoItemV2.Aplicar(item);
                if (item.equipavel) ferramentas.Add(item);
            }
            ferramentas.Sort((a, b) => a.ordemBarra != b.ordemBarra ? a.ordemBarra.CompareTo(b.ordemBarra) : string.CompareOrdinal(a.id, b.id));
            equipaveis = new string[ferramentas.Count];
            for (int i = 0; i < ferramentas.Count; i++) equipaveis[i] = ferramentas[i].id;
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
            equipaveis = null;
            nomes.Clear();
            versaoNomes = -1;
        }

        // ---------- Padrões ----------

        public static List<ItemDefinicao> CriarItensPadrao()
        {
            return new List<ItemDefinicao>
            {
                // Materiais
                NovoItem("tabua", Textos.T("item.tabua"), new Color(0.72f, 0.50f, 0.30f), FormaItem.Tabua),
                NovoItem("folha", Textos.T("item.folha"), new Color(0.35f, 0.70f, 0.25f), FormaItem.Folha),
                NovoItem("plastico", Textos.T("item.plastico"), new Color(0.85f, 0.92f, 0.98f), FormaItem.Plastico),
                NovoItem("barril", Textos.T("item.barril"), new Color(0.62f, 0.32f, 0.20f), FormaItem.Barril),
                NovoItem("corda", Textos.T("item.corda"), new Color(0.88f, 0.78f, 0.52f), FormaItem.Corda),
                NovoItem("pedra", Textos.T("item.pedra"), new Color(0.56f, 0.56f, 0.58f), FormaItem.Pedra),
                NovoItem("peca_motor", Textos.T("item.peca_motor"), new Color(0.42f, 0.47f, 0.52f), FormaItem.PecaMotor),

                // Comida e bebida
                NovoItem("copo", Textos.T("item.copo"), new Color(0.92f, 0.92f, 0.92f), FormaItem.Copo),
                NovoItem("copo_agua", Textos.T("item.copo_agua"), new Color(0.50f, 0.80f, 1.00f), FormaItem.Copo, sede: 40f, sobra: "copo"),
                NovoItem("batata", Textos.T("item.batata"), new Color(0.76f, 0.60f, 0.36f), FormaItem.Batata, fome: 6f),
                NovoItem("batata_assada", Textos.T("item.batata_assada"), new Color(0.92f, 0.62f, 0.25f), FormaItem.Batata, fome: 35f),
                NovoItem("peixe_cru", Textos.T("item.peixe_cru"), new Color(0.62f, 0.75f, 0.85f), FormaItem.Peixe, fome: 8f),
                NovoItem("peixe_assado", Textos.T("item.peixe_assado"), new Color(0.88f, 0.6f, 0.3f), FormaItem.Peixe, fome: 30f),
                NovoItem("carne_tubarao", Textos.T("item.carne_tubarao"), new Color(0.85f, 0.45f, 0.45f), FormaItem.Carne, fome: 10f),
                NovoItem("carne_tubarao_assada", Textos.T("item.carne_tubarao_assada"), new Color(0.7f, 0.38f, 0.2f), FormaItem.Carne, fome: 45f),
                NovoItem("coco", Textos.T("item.coco"), new Color(0.55f, 0.38f, 0.22f), FormaItem.Coco, fome: 6f, sede: 18f),

                // Ferramentas
                NovoItem("gancho", Textos.T("item.gancho"), new Color(0.60f, 0.45f, 0.30f), FormaItem.Lanca),
                NovoItem("lanca", Textos.T("item.lanca"), new Color(0.60f, 0.45f, 0.30f), FormaItem.Lanca),
                NovoItem("vara", Textos.T("item.vara"), new Color(0.78f, 0.58f, 0.36f), FormaItem.Vara),

                // Estações (feitas na mochila, colocadas com Construir)
                NovoItem("ancora", Textos.T("item.ancora"), new Color(0.55f, 0.48f, 0.38f), FormaItem.Estacao),
                NovoItem("purificador", Textos.T("item.purificador"), new Color(0.70f, 0.76f, 0.82f), FormaItem.Estacao),
                NovoItem("grelha", Textos.T("item.grelha"), new Color(0.36f, 0.36f, 0.40f), FormaItem.Estacao),
                NovoItem("rede", Textos.T("item.rede"), new Color(0.85f, 0.78f, 0.6f), FormaItem.Estacao),
                NovoItem("horta", Textos.T("item.horta"), new Color(0.45f, 0.65f, 0.3f), FormaItem.Estacao),
                NovoItem("vela", Textos.T("item.vela"), new Color(0.95f, 0.92f, 0.85f), FormaItem.Estacao),
                NovoItem("cama", Textos.T("item.cama"), new Color(0.75f, 0.55f, 0.35f), FormaItem.Estacao),

                // Fase 1 (V1-02 e V1-03)
                NovoItem(BausDaJangada.Pequeno, Textos.T("item.bau_pequeno"), new Color(0.66f, 0.46f, 0.27f), FormaItem.Estacao),
                NovoItem(BausDaJangada.Grande, Textos.T("item.bau_grande"), new Color(0.58f, 0.40f, 0.24f), FormaItem.Estacao),
                NovoItem("tinta", Textos.T("item.tinta"), new Color(0.35f, 0.55f, 0.80f), FormaItem.Copo),
                NovoAlforje(),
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
                NovaReceita("ancora", 1, 11, new Ingrediente("tabua", Balanceamento.Atual.ancoraTabuas), new Ingrediente("corda", Balanceamento.Atual.ancoraCordas), new Ingrediente("plastico", Balanceamento.Atual.ancoraPlasticos)),
                NovaReceita("cama", 1, 10, new Ingrediente("tabua", 5), new Ingrediente("folha", 6), new Ingrediente("corda", 2)),
                NovaReceita(BausDaJangada.Pequeno, 1, 13, new Ingrediente("tabua", 6), new Ingrediente("corda", 2)),
                NovaReceita(BausDaJangada.Grande, 1, 14, new Ingrediente("tabua", 14), new Ingrediente("corda", 4), new Ingrediente("pedra", 4)),
                NovaReceita("tinta", 4, 15, new Ingrediente("folha", 3), new Ingrediente("pedra", 1)),
                // Usa os recursos que só a Savana tem: 5 madeiras secas e 5 fibras dão os 2 alforjes possíveis.
                NovaReceita("alforje", 1, 16, new Ingrediente("madeira_seca", 2), new Ingrediente("fibra", 2), new Ingrediente("corda", 4)),
            };
        }

        private static ItemDefinicao NovoAlforje()
        {
            ItemDefinicao alforje = NovoItem("alforje", Textos.T("item.alforje"), new Color(0.60f, 0.42f, 0.26f), FormaItem.Corda);
            var efeito = ScriptableObject.CreateInstance<EfeitoAmpliarMochila>();
            efeito.name = "Efeito alforje";
            alforje.categoria = CategoriaItem.Equipamento;
            alforje.pilhaMaxima = 2;
            alforje.efeitos = new EfeitoItem[] { efeito };
            alforje.versaoDados = 2; // já no formato novo: a migração não mexe
            return alforje;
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
