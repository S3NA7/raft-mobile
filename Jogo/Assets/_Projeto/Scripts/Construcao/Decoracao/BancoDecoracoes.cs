using System;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;

namespace Jogo.Construcao
{
    /// <summary>
    /// Catálogo das decorações livres da jangada (V1-02), definido por código como <see cref="BancoItens"/>.
    /// Todas têm prefixo "deco_" para nunca colidir com itens, peças estruturais ou estações.
    /// </summary>
    public static class BancoDecoracoes
    {
        private static readonly MedidaDecoracao MedidaPadrao = new MedidaDecoracao(0.3f, 0.5f);
        private static readonly DecoracaoDefinicao[] todas;
        private static readonly Dictionary<string, DecoracaoDefinicao> porId;

        /// <summary>Lista ordenada de todas as decorações disponíveis no painel de construção.</summary>
        public static IReadOnlyList<DecoracaoDefinicao> Todas => todas;

        /// <summary>
        /// Consulta de raio e altura criada uma vez só (0 alocação por chamada).
        /// Para id desconhecido, devolve raio 0,3 m e altura 0,5 m.
        /// </summary>
        public static readonly Func<string, MedidaDecoracao> Medidas = ObterMedida;

        static BancoDecoracoes()
        {
            // Medidas reais dos prefabs (log do MontarDecoracoes, 30/11/2026), em metros. Redonda: raio e altura.
            // Retangular: metade da largura, metade do fundo e altura; o retângulo gira com o móvel.
            // O teste MedidasDoCatalogoSaoAsDosPrefabs confere: mudou o tamanho do modelo, atualize aqui.
            todas = new[]
            {
                DecoracaoDefinicao.Redonda("deco_barril", 0.275f, 0.56f,
                    new Ingrediente("tabua", 2), new Ingrediente("corda", 1)),
                DecoracaoDefinicao.Retangular("deco_caixote", 0.250f, 0.250f, 0.50f,
                    new Ingrediente("tabua", 2), new Ingrediente("corda", 1)),
                DecoracaoDefinicao.Retangular("deco_caixotes", 0.440f, 0.475f, 0.90f,
                    new Ingrediente("tabua", 5), new Ingrediente("corda", 2)),
                DecoracaoDefinicao.Retangular("deco_mesa", 0.350f, 0.350f, 0.70f,
                    new Ingrediente("tabua", 4), new Ingrediente("corda", 1)),
                DecoracaoDefinicao.Retangular("deco_mesa_grande", 0.650f, 0.650f, 0.65f,
                    new Ingrediente("tabua", 6), new Ingrediente("corda", 2)),
                DecoracaoDefinicao.Retangular("deco_cadeira", 0.250f, 0.250f, 0.82f,
                    new Ingrediente("tabua", 2), new Ingrediente("corda", 1)),
                DecoracaoDefinicao.Redonda("deco_banco", 0.240f, 0.32f,
                    new Ingrediente("tabua", 2)),
                DecoracaoDefinicao.Retangular("deco_estante", 0.500f, 0.125f, 0.98f,
                    new Ingrediente("tabua", 5), new Ingrediente("corda", 2)),
                DecoracaoDefinicao.Redonda("deco_velas", 0.110f, 0.38f,
                    new Ingrediente("folha", 2), new Ingrediente("corda", 1), new Ingrediente("pedra", 1)),
                DecoracaoDefinicao.Redonda("deco_garrafas", 0.070f, 0.22f,
                    new Ingrediente("plastico", 2)),
                DecoracaoDefinicao.Retangular("deco_lanterna", 0.140f, 0.140f, 0.40f,
                    new Ingrediente("pedra", 2), new Ingrediente("plastico", 1), new Ingrediente("corda", 1)),
                DecoracaoDefinicao.Retangular("deco_banco_longo", 0.600f, 0.225f, 0.30f,
                    new Ingrediente("tabua", 4), new Ingrediente("corda", 2)),
            };

            porId = new Dictionary<string, DecoracaoDefinicao>(todas.Length, StringComparer.Ordinal);
            for (int i = 0; i < todas.Length; i++)
            {
                porId[todas[i].id] = todas[i];
            }
        }

        /// <summary>Definição da decoração pelo id, ou null se não existir.</summary>
        public static DecoracaoDefinicao De(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return porId.TryGetValue(id, out DecoracaoDefinicao definicao) ? definicao : null;
        }

        private static MedidaDecoracao ObterMedida(string id)
        {
            if (string.IsNullOrEmpty(id)) return MedidaPadrao;
            return porId.TryGetValue(id, out DecoracaoDefinicao definicao)
                ? definicao.Medida
                : MedidaPadrao;
        }
    }
}
