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
        /// <summary>Uma receita foi fabricada (id do resultado).</summary>
        public event Action<string> Fabricou;
        /// <summary>O save terminou (true = gravado e conferido).</summary>
        public event Action<bool> Salvou;

        public void AvisarJogadorFerido(float valor) => JogadorFerido?.Invoke(valor);
        public void AvisarDesmaiou() => JogadorDesmaiou?.Invoke();
        public void AvisarFabricou(string id) => Fabricou?.Invoke(id);
        public void AvisarSalvou(bool ok) => Salvou?.Invoke(ok);
    }
}
