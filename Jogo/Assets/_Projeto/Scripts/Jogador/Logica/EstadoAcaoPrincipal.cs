namespace Jogo.Jogador
{
    /// <summary>Após cancelar, só um novo toque pode iniciar outra ação.</summary>
    public sealed class EstadoAcaoPrincipal
    {
        public bool Apertou { get; private set; }
        public bool Segurando { get; private set; }
        public bool Soltou { get; private set; }
        private bool aguardarSoltar;
        public void Cancelar() { Apertou = Segurando = Soltou = false; aguardarSoltar = true; }
        public void Atualizar(bool pressionado, bool bloqueado)
        {
            if (bloqueado) { Cancelar(); return; }
            if (aguardarSoltar)
            {
                Apertou = Segurando = Soltou = false;
                if (!pressionado) aguardarSoltar = false;
                return;
            }
            Apertou = pressionado && !Segurando;
            Soltou = !pressionado && Segurando;
            Segurando = pressionado;
        }
    }
}
