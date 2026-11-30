using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Catálogo das peças da construção 3D (V1-02): lê Resources/Pecas e completa com os padrões daqui, como o
    /// <see cref="BancoItens"/>. A fundação não está aqui (o custo dela continua no Balanceamento).
    /// </summary>
    public static class BancoPecas
    {
        private static List<PecaDefinicao> todas;

        public static List<PecaDefinicao> Todas
        {
            get { Garantir(); return todas; }
        }

        public static PecaDefinicao De(string tipo)
        {
            Garantir();
            for (int i = 0; i < todas.Count; i++) if (todas[i].tipo == tipo) return todas[i];
            return null;
        }

        private static void Garantir()
        {
            if (todas != null) return;
            todas = new List<PecaDefinicao>();
            foreach (PecaDefinicao peca in Resources.LoadAll<PecaDefinicao>("Pecas"))
                if (peca != null && !string.IsNullOrEmpty(peca.tipo)) todas.Add(peca);
            foreach (PecaDefinicao padrao in CriarPadroes())
                if (!todas.Exists(p => p.tipo == padrao.tipo)) todas.Add(padrao);
            todas.Sort((a, b) => a.ordem.CompareTo(b.ordem));
        }

        public static List<PecaDefinicao> CriarPadroes()
        {
            Balanceamento b = Balanceamento.Atual;
            return new List<PecaDefinicao>
            {
                Nova(TiposPeca.Pilar, 10, new Ingrediente("tabua", 2)),
                Nova(TiposPeca.Piso, 20, new Ingrediente("tabua", 3), new Ingrediente("corda", 1)),
                Nova(TiposPeca.Parede, 30, new Ingrediente("tabua", 3), new Ingrediente("corda", 1)),
                Nova(TiposPeca.MeiaParede, 40, new Ingrediente("tabua", b.paredeTabuas), new Ingrediente("corda", b.paredeCordas)),
                Nova(TiposPeca.Janela, 50, new Ingrediente("tabua", 3), new Ingrediente("corda", 1), new Ingrediente("plastico", 1)),
                Nova(TiposPeca.Porta, 60, new Ingrediente("tabua", 4), new Ingrediente("corda", 2)),
                Nova(TiposPeca.Cerca, 70, new Ingrediente("tabua", 1), new Ingrediente("corda", 1)),
                Nova(TiposPeca.Escada, 80, new Ingrediente("tabua", 5), new Ingrediente("corda", 2)),
                Nova(TiposPeca.EscadaMao, 90, new Ingrediente("tabua", 2), new Ingrediente("corda", 2)),
                Nova(TiposPeca.Telhado, 100, new Ingrediente("tabua", 2), new Ingrediente("folha", 4)),
                Nova(TiposPeca.TelhadoInclinado, 110, new Ingrediente("tabua", 2), new Ingrediente("folha", 5)),
            };
        }

        private static PecaDefinicao Nova(string tipo, int ordem, params Ingrediente[] custo)
        {
            var peca = ScriptableObject.CreateInstance<PecaDefinicao>();
            peca.name = "peca_" + tipo;
            peca.tipo = tipo;
            peca.ordem = ordem;
            peca.custo = custo;
            return peca;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => todas = null;
    }
}
