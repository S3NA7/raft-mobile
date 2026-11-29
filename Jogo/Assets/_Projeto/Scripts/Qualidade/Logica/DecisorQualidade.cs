namespace Jogo.Qualidade
{
    /// <summary>O que o <see cref="DecisorQualidade"/> mandou fazer.</summary>
    public enum AcaoQualidade
    {
        Nenhuma,
        BaixarResolucao,
        BaixarPerfil,
        SubirResolucao,
        SubirPerfil,
    }

    /// <summary>Números das regras (vêm da ConfiguracaoQualidade).</summary>
    public struct RegrasQualidade
    {
        /// <summary>Quadro acima disto (ms) conta como lento. Plano: 17,5 ms.</summary>
        public float limiteMsBaixar;
        /// <summary>Segundos seguidos lento até baixar. Plano: 5 s.</summary>
        public float segundosParaBaixar;
        /// <summary>Quadro abaixo disto (ms) conta como folgado (dá para subir).</summary>
        public float limiteMsSubir;
        /// <summary>Segundos seguidos folgado (e frio) até subir. "Sobe de volta devagar."</summary>
        public float segundosParaSubir;
        /// <summary>Estado térmico do Android a partir do qual baixa na hora (2 = moderado).</summary>
        public int termicoParaBaixar;
        /// <summary>Estado térmico máximo para poder subir (0 = normal).</summary>
        public int termicoMaximoParaSubir;
        /// <summary>Segundos sem mexer depois de cada mudança (evita ficar oscilando).</summary>
        public float esperaDepoisDeMudar;
        /// <summary>Quantos degraus de resolução antes de trocar de perfil.</summary>
        public int degrausResolucao;
        /// <summary>Quanto cada degrau tira da resolução do perfil (0,05 = 5%).</summary>
        public float tamanhoDegrau;
        /// <summary>
        /// Se cair de novo até este tempo (s) depois de subir, a subida "não deu certo": a próxima
        /// tentativa para aquele nível exige o dobro de folga (evita ficar subindo e descendo).
        /// </summary>
        public float janelaConfirmacao;
        /// <summary>
        /// M5-03: trocar o asset do URP é o que trava (as 2 travadas do protótipo E1c); a troca de PERFIL exige este
        /// múltiplo do tempo lento/folgado de um degrau de resolução. 0 ou 1 = mesmo tempo.
        /// </summary>
        public float multiplicadorTrocaPerfil;
    }

    /// <summary>
    /// Regras da qualidade automática (seção 3 do plano), em lógica pura para dar para testar:
    /// se o quadro passa do limite por alguns segundos, ou o Android avisa que está esquentando,
    /// baixa primeiro a resolução (em degraus) e depois um perfil. Quando esfria e sobra tempo,
    /// sobe de volta devagar: primeiro a resolução, depois o perfil.
    /// </summary>
    public class DecisorQualidade
    {
        /// <summary>Máximo de vezes que a folga exigida dobra para um nível (30 s → 8 min).</summary>
        private const int MaximoDobras = 4;

        private readonly RegrasQualidade regras;
        private readonly int perfilMaximo;
        private float segundosLento;
        private float segundosFolgado;
        private float espera;
        private float esperaTermica;

        // Subidas que não deram certo, por nível de destino (perfil e degrau).
        private readonly int[] falhas;
        private int destinoUltimaSubida = -1;
        private float tempoDesdeSubida;

        /// <summary>Perfil atual (0 = Baixo, 1 = Médio, 2 = Alto).</summary>
        public int Perfil { get; private set; }

        /// <summary>Degraus de resolução tirados do perfil atual (0 = resolução cheia do perfil).</summary>
        public int Degrau { get; private set; }

        /// <summary>Fração da resolução do perfil em uso agora (1 = cheia).</summary>
        public float FatorResolucao => 1f - Degrau * regras.tamanhoDegrau;

        public DecisorQualidade(RegrasQualidade regras, int perfilInicial, int perfilMaximo)
        {
            this.regras = regras;
            this.perfilMaximo = perfilMaximo;
            Perfil = perfilInicial < 0 ? 0 : (perfilInicial > perfilMaximo ? perfilMaximo : perfilInicial);
            falhas = new int[(perfilMaximo + 1) * (regras.degrausResolucao + 1)];
        }

        /// <summary>
        /// Recebe a medição de um trecho de <paramref name="segundos"/> (tempo médio do quadro em ms e
        /// estado térmico do Android, ou -1 se o aparelho não informar) e diz o que fazer.
        /// </summary>
        public AcaoQualidade Atualizar(float segundos, float msQuadro, int estadoTermico)
        {
            tempoDesdeSubida += segundos;
            if (espera > 0f) espera -= segundos;
            if (esperaTermica > 0f) esperaTermica -= segundos;

            // Calor baixa na hora, mesmo logo depois de uma subida; só espera entre uma redução térmica e outra.
            bool quente = estadoTermico >= regras.termicoParaBaixar;
            if (quente && esperaTermica <= 0f)
            {
                AcaoQualidade acaoTermica = Baixar();
                esperaTermica = regras.esperaDepoisDeMudar;
                return acaoTermica;
            }
            if (espera > 0f) return AcaoQualidade.Nenhuma;

            bool frio = estadoTermico <= regras.termicoMaximoParaSubir; // -1 (sem dado) conta como frio
            segundosLento = msQuadro > regras.limiteMsBaixar ? segundosLento + segundos : 0f;
            segundosFolgado = msQuadro < regras.limiteMsSubir && frio ? segundosFolgado + segundos : 0f;

            float fatorPerfil = regras.multiplicadorTrocaPerfil > 1f ? regras.multiplicadorTrocaPerfil : 1f;
            bool proximaBaixaTrocaPerfil = Degrau >= regras.degrausResolucao;
            if (segundosLento >= regras.segundosParaBaixar * (proximaBaixaTrocaPerfil ? fatorPerfil : 1f)) return Baixar();
            int destino = DestinoDaSubida();
            bool proximaSubidaTrocaPerfil = Degrau == 0;
            if (destino >= 0 && segundosFolgado >= FolgaExigida(destino) * (proximaSubidaTrocaPerfil ? fatorPerfil : 1f)) return Subir();
            return AcaoQualidade.Nenhuma;
        }

        /// <summary>Folga exigida para subir até um nível: dobra a cada subida que não deu certo.</summary>
        private float FolgaExigida(int destino)
        {
            int dobras = falhas[destino] < MaximoDobras ? falhas[destino] : MaximoDobras;
            return regras.segundosParaSubir * (1 << dobras);
        }

        private int Chave(int perfil, int degrau) => perfil * (regras.degrausResolucao + 1) + degrau;

        /// <summary>Nível para onde a próxima subida levaria (-1 se já está no máximo).</summary>
        private int DestinoDaSubida()
        {
            if (Degrau > 0) return Chave(Perfil, Degrau - 1);
            if (Perfil < perfilMaximo) return Chave(Perfil + 1, 0);
            return -1;
        }

        private AcaoQualidade Baixar()
        {
            // Caiu logo depois de subir para este nível: a subida não deu certo.
            if (destinoUltimaSubida == Chave(Perfil, Degrau) && tempoDesdeSubida < regras.janelaConfirmacao)
            {
                falhas[destinoUltimaSubida]++;
            }
            destinoUltimaSubida = -1;

            AcaoQualidade acao = AcaoQualidade.Nenhuma;
            if (Degrau < regras.degrausResolucao)
            {
                Degrau++;
                acao = AcaoQualidade.BaixarResolucao;
            }
            else if (Perfil > 0)
            {
                Perfil--;
                Degrau = 0;
                acao = AcaoQualidade.BaixarPerfil;
            }
            Recomecar();
            return acao;
        }

        private AcaoQualidade Subir()
        {
            destinoUltimaSubida = DestinoDaSubida();
            tempoDesdeSubida = 0f;
            AcaoQualidade acao = AcaoQualidade.Nenhuma;
            if (Degrau > 0)
            {
                Degrau--;
                acao = AcaoQualidade.SubirResolucao;
            }
            else if (Perfil < perfilMaximo)
            {
                Perfil++;
                acao = AcaoQualidade.SubirPerfil;
            }
            Recomecar();
            return acao;
        }

        private void Recomecar()
        {
            segundosLento = 0f;
            segundosFolgado = 0f;
            espera = regras.esperaDepoisDeMudar;
        }
    }
}
