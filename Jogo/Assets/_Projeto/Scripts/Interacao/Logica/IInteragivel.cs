using Jogo.Itens;
using UnityEngine;
namespace Jogo.Interacao
{
    public enum ResultadoInteracao { Indisponivel, Concluida, FaltamRecursos }
    public interface ICapacidadesInteracao
    {
        Inventario Inventario { get; }
        float HoraDoDia { get; }
        bool Ancorada { get; }
        void Coletar(ItemDefinicao item, int quantidade);
        /// <summary>Cabe na mochila? Se não couber, o item fica no mundo (V1-03).</summary>
        bool PodeColetar(string id, int quantidade);
        void AbrirBau(Jogo.Core.DadosEstacao estacao);
        void RegistrarColetaIlha(string id);
        void Dar(string id, int quantidade);
        void Avisar(string texto);
        void DefinirCama(Vector2Int celula, int andar = 0);
        void Dormir();
        void Ancorar(bool ancorada);
    }
    public readonly struct ContextoInteracao
    {
        public readonly ICapacidadesInteracao capacidades;
        public readonly string itemNaMao;
        public readonly float distancia, rumo;
        public ContextoInteracao(ICapacidadesInteracao capacidades, string itemNaMao, float distancia = 0f, float rumo = 0f)
        { this.capacidades = capacidades; this.itemNaMao = itemNaMao; this.distancia = distancia; this.rumo = rumo; }
    }
    public interface IInteragivel
    {
        int Prioridade { get; }
        bool PodeInteragir(in ContextoInteracao contexto);
        string Rotulo(in ContextoInteracao contexto);
        ResultadoInteracao Interagir(in ContextoInteracao contexto);
    }
    public static class SelecaoInteracao
    {
        public static bool Melhor(int prioridade, float nota, int prioridadeAtual, float notaAtual) =>
            prioridade > prioridadeAtual || (prioridade == prioridadeAtual && nota < notaAtual);
        public static bool NoCone(float distancia, float angulo, float alcance) => distancia <= alcance && angulo <= 30f;
    }
}
