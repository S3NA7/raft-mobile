using Jogo.Core;
using Jogo.Itens;

namespace Jogo.Construcao
{
    /// <summary>Definição de uma decoração livre colocada sobre pisos da jangada (V1-02).</summary>
    public sealed class DecoracaoDefinicao
    {
        public string id;
        public Ingrediente[] custo;
        public float raio, altura;
        /// <summary>Metade da largura e do fundo, antes do giro; 0 quando a base é redonda.</summary>
        public float meiaLargura, meioFundo;

        public bool Retangulo => meiaLargura > 0f && meioFundo > 0f;
        public MedidaDecoracao Medida => Retangulo
            ? new MedidaDecoracao(meiaLargura, meioFundo, altura) : new MedidaDecoracao(raio, altura);

        public string Nome => Textos.T("decoracao." + id);

        public DecoracaoDefinicao() { }

        public DecoracaoDefinicao(string id, float raio, float altura, params Ingrediente[] custo)
        {
            this.id = id;
            this.raio = raio;
            this.altura = altura;
            this.custo = custo;
        }

        public static DecoracaoDefinicao Redonda(string id, float raio, float altura, params Ingrediente[] custo) =>
            new DecoracaoDefinicao(id, raio, altura, custo);

        public static DecoracaoDefinicao Retangular(string id, float meiaLargura, float meioFundo, float altura,
            params Ingrediente[] custo)
        {
            var medida = new MedidaDecoracao(meiaLargura, meioFundo, altura);
            return new DecoracaoDefinicao(id, medida.raio, altura, custo) { meiaLargura = meiaLargura, meioFundo = meioFundo };
        }
    }
}
