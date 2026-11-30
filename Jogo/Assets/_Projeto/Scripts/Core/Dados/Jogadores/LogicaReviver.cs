using System.Collections.Generic;

namespace Jogo.Core
{
    /// <summary>Regras sem cena. O host deve executar os pedidos na thread principal, em ordem.</summary>
    public static class LogicaReviver
    {
        // Também barra reentrada por eventos de vida durante a aplicação do primeiro pedido.
        private static readonly object exclusao = new object();
        private static bool aplicando;

        /// <summary>
        /// Em Partida.Vida.AoMorrerJogador, consultar ANTES de TentarSegundaChance:
        /// true mantém a vida zerada (Partida.Caido/JogadorControle.Estado já refletem isso);
        /// false mantém o caminho atual, segunda chance seguida de Desmaiar.
        /// Reconsultar enquanto aguarda ajuda, inclusive após a saída do último amigo.
        /// Não desabilitar o controle para representar a queda: isso tornaria Ativo falso.
        /// </summary>
        public static bool DeveFicarCaido(IJogadorAlvo alvo, IReadOnlyList<IJogadorAlvo> jogadores)
        {
            if (alvo == null || !alvo.Ativo || !Finito(alvo.Vida) || alvo.Vida > 0f ||
                jogadores == null || jogadores.Count < 2 || jogadores.Count > 4) return false;

            for (int i = 0; i < jogadores.Count; i++)
            {
                IJogadorAlvo amigo = jogadores[i];
                if (amigo != null && amigo.IdJogador != alvo.IdJogador && VivoAtivo(amigo)) return true;
            }
            return false;
        }

        public static bool PodeReviver(IJogadorAlvo autor, IJogadorAlvo alvo,
            IAlvoRevivivel revivivel, float distanciaMaxima)
        {
            if (!VivoAtivo(autor) || alvo == null || revivivel == null ||
                ReferenceEquals(autor, alvo) || autor.IdJogador == alvo.IdJogador ||
                !alvo.Ativo || alvo.Estado != EstadoJogadorAlvo.Caido ||
                !Finito(alvo.Vida) || alvo.Vida > 0f || !revivivel.PodeReviver ||
                !Finito(distanciaMaxima) || distanciaMaxima < 0f) return false;

            var origem = autor.Posicao;
            var destino = alvo.Posicao;
            if (!Finito(origem.x) || !Finito(origem.y) || !Finito(origem.z) ||
                !Finito(destino.x) || !Finito(destino.y) || !Finito(destino.z)) return false;
            // Double evita que coordenadas finitas grandes virem infinito ao elevar ao quadrado.
            double x = (double)origem.x - destino.x;
            double y = (double)origem.y - destino.y;
            double z = (double)origem.z - destino.z;
            return x * x + y * y + z * z <= (double)distanciaMaxima * distanciaMaxima;
        }

        /// <summary>
        /// Revalida no instante da ação. Reviver deve atualizar vida/estado de forma síncrona;
        /// só há sucesso quando o alvo realmente saiu de Caído. Não consome inventário.
        /// </summary>
        public static bool TentarReviver(IJogadorAlvo autor, IJogadorAlvo alvo,
            IAlvoRevivivel revivivel, float distanciaMaxima, float fracaoVida)
        {
            if (!Finito(fracaoVida) || fracaoVida <= 0f || fracaoVida > 1f) return false;
            lock (exclusao)
            {
                if (aplicando || !PodeReviver(autor, alvo, revivivel, distanciaMaxima)) return false;
                aplicando = true;
                try
                {
                    revivivel.Reviver(fracaoVida);
                    return VivoAtivo(alvo) && !revivivel.PodeReviver;
                }
                finally { aplicando = false; }
            }
        }

        private static bool VivoAtivo(IJogadorAlvo alvo) => alvo != null && alvo.Ativo &&
            alvo.Estado == EstadoJogadorAlvo.Vivo && Finito(alvo.Vida) && alvo.Vida > 0f;

        private static bool Finito(float valor) => !float.IsNaN(valor) && !float.IsInfinity(valor);
    }
}
