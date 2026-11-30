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

        public string Nome => Textos.T("decoracao." + id);

        public DecoracaoDefinicao() { }

        public DecoracaoDefinicao(string id, float raio, float altura, params Ingrediente[] custo)
        {
            this.id = id;
            this.raio = raio;
            this.altura = altura;
            this.custo = custo;
        }
    }
}
