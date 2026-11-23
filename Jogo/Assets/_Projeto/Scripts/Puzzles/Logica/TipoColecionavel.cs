namespace Jogo.Puzzles
{
    /// <summary>
    /// Categorias de itens escondidos nas ilhas (GDD seção 8.3).
    /// Fica em Jogo.Core para o Diário e outros módulos lerem sem depender da cena.
    /// </summary>
    public enum TipoColecionavel
    {
        Pista,
        Chave,
        Artefato,
        Blueprint,
        Recurso,
    }
}
