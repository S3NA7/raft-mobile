using Jogo.Interacao;
namespace Jogo.Core
{
    public partial class Partida : ICapacidadesInteracao
    {
        public float HoraDoDia => Estado.horaDoDia;
        public bool Ancorada => Estado.ancorada;
        public void RegistrarColetaIlha(string id)
        {
            if (!string.IsNullOrEmpty(id) && !Estado.coletadosNaIlha.Contains(id)) Estado.coletadosNaIlha.Add(id);
        }
    }
}
