namespace Jogo.Core
{
    public static class RegrasAncora
    {
        public static bool TemEstacao(DadosJangada jangada)
        {
            if (jangada?.estacoes == null) return false;
            foreach (var estacao in jangada.estacoes) if (estacao.tipo == "ancora") return true;
            return false;
        }
        public static bool CorrigirSaveAntigo(EstadoJogo estado)
        {
            if (!estado.ancorada || TemEstacao(estado.jangada)) return false;
            estado.ancorada = false;
            return true;
        }
    }
}
