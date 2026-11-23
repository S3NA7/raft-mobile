using System;

namespace Jogo.Core
{
    /// <summary>
    /// Eventos da partida (E1a, GDD 0.4): pertencem à Partida (instância), então morrem com ela e não
    /// vazam entre cenas. São só NOTIFICAÇÕES (quem escuta não devolve nada); comandos com resultado
    /// continuam sendo métodos. Quem escuta não deve alocar memória por evento. As fontes da expansão
    /// (XP, ilhas, navios, aviões) entram nas fases dela.
    /// </summary>
    public class EventosPartida
    {
        /// <summary>O jogador levou dano (valor).</summary>
        public event Action<float> JogadorFerido;
        /// <summary>A vida zerou e o jogador acordou na cama ou numa fundação.</summary>
        public event Action JogadorDesmaiou;
        /// <summary>O kit de reviver levantou o jogador (E7): a HUD escurece a tela por um instante.</summary>
        public event Action JogadorRevivido;
        /// <summary>Uma receita foi fabricada (id do resultado).</summary>
        public event Action<string> Fabricou;
        /// <summary>O save terminou (true = gravado e conferido).</summary>
        public event Action<bool> Salvou;

        public event Action<string> Construiu;
        public event Action<string> PecaDestruida;
        public event Action TubaraoEspantado;
        public event Action TubaraoMorto;
        public event Action<Jogo.Combate.Dano> TubaraoAtingido;
        public void AvisarConstruiu(string tipo) => Construiu?.Invoke(tipo);
        public void AvisarPecaDestruida(string tipo) => PecaDestruida?.Invoke(tipo);
        public void AvisarTubaraoEspantado() => TubaraoEspantado?.Invoke();
        public void AvisarTubaraoMorto() => TubaraoMorto?.Invoke();
        public void AvisarTubaraoAtingido(Jogo.Combate.Dano dano) => TubaraoAtingido?.Invoke(dano);
        public void Limpar()
        {
            JogadorFerido = null; JogadorDesmaiou = null; JogadorRevivido = null; Fabricou = null; Salvou = null;
            Construiu = null; PecaDestruida = null; TubaraoEspantado = null; TubaraoMorto = null; TubaraoAtingido = null;
        }
        public void AvisarJogadorFerido(float valor) => JogadorFerido?.Invoke(valor);
        public void AvisarDesmaiou() => JogadorDesmaiou?.Invoke();
        public void AvisarRevivido() => JogadorRevivido?.Invoke();
        public void AvisarFabricou(string id) => Fabricou?.Invoke(id);
        public void AvisarSalvou(bool ok) => Salvou?.Invoke(ok);
    }
}
