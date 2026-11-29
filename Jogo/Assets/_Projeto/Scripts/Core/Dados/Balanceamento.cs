using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Todos os números de equilíbrio do jogo num lugar só (asset em Resources/Balanceamento).
    /// Mude no Inspector para deixar o jogo mais fácil ou mais difícil.
    /// </summary>
    [CreateAssetMenu(fileName = "Balanceamento", menuName = "Jogo/Balanceamento")]
    public class Balanceamento : ScriptableObject
    {
        [Header("Sobrevivência (0 a 100)")]
        public float vidaMaximaJogador = 100f;
        public float vidaAposDesmaio = 60f;
        public float vidaMaximaFundacao = 100f;
        // Zero preserva a cadência atual. O componente já aceita uma janela curta por alvo.
        [Min(0f)] public float invencibilidadeJogador = 0f;
        [Min(0f)] public float invencibilidadeTubarao = 0f;
        public int carnePorTubarao = 2;
        public float fomePorMinuto = 5f;
        public float sedePorMinuto = 7f;
        [Tooltip("Vida perdida por segundo quando a fome ou a sede chegam a zero.")]
        public float danoSemComidaOuAgua = 1.5f;
        [Tooltip("Vida recuperada por segundo quando fome e sede estão acima de 50.")]
        public float regeneracao = 0.3f;
        [Tooltip("Abaixo deste valor a barra pisca e aparece um aviso.")]
        public float avisoAbaixoDe = 25f;

        [Header("Construção")]
        public int fundacaoTabuas = 2;
        public int fundacaoPlasticos = 1;
        public int paredeTabuas = 2;
        public int paredeCordas = 1;
        public int consertoTabuas = 1;
        public int ancoraTabuas = 6;
        public int ancoraCordas = 4;
        public int ancoraPlasticos = 2;

        [Header("Estações (segundos)")]
        public float tempoPurificar = 20f;
        public float tempoAssar = 15f;
        public float tempoHorta = 180f;
        public int colheitaHorta = 3;

        [Header("Rede de coleta")]
        public float raioRede = 2.2f;
        public int capacidadeRede = 12;

        [Header("Vela e vento")]
        [Tooltip("Velocidade extra da jangada com a vela a favor do vento, em m/s.")]
        public float velocidadeVela = 2.2f;

        [Header("Dia e noite")]
        [Tooltip("Duração de um dia inteiro (dia + noite), em minutos.")]
        public float duracaoDiaMinutos = 12f;

        [Header("Pesca (segundos)")]
        public float pescaEsperaMinima = 4f;
        public float pescaEsperaMaxima = 12f;
        [Tooltip("Tempo para tocar no botão depois que o peixe morde.")]
        public float janelaFisgar = 1.6f;

        [Header("Entulho no mar")]
        public float intervaloEntulho = 2.2f;
        public int maximoEntulho = 30;
        public float distanciaEntulho = 34f;
        public float larguraEntulho = 11f;

        [Header("Correnteza")]
        [Tooltip("Velocidade com que a jangada é levada, em metros por segundo.")]
        public float velocidadeDeriva = 0.8f;

        [Header("Origem flutuante")]
        [Tooltip("Distância horizontal da jangada até recentrar a cena, em metros.")]
        [Min(1f)] public float limiteOrigemFlutuante = 1000f;

        [Header("Teste de viagem (C0-13)")]
        [Min(1f)] public float velocidadeTesteViagem = 500f;
        [Min(0.001f)] public float toleranciaAguaTesteViagem = 0.001f;
        [Min(0.001f)] public float toleranciaJogadorTesteViagem = 0.02f;

        [Header("Ilha")]
        public float distanciaIlha = 300f;
        public float desvioLateralIlha = 24f;

        [Header("Tubarão")]
        [Tooltip("Segundos de jogo até o primeiro ataque.")]
        public float primeiroAtaque = 180f;
        public float intervaloAtaqueMinimo = 90f;
        public float intervaloAtaqueMaximo = 130f;
        public float danoMordidaJangada = 12f;

        [Header("Respiro entre encontros (M6-02, segundos de jogo)")]
        [Tooltip("Navio pirata não começa logo depois de desmaiar ou reviver.")]
        public float respiroAposRetorno = 180f;
        [Tooltip("Navio pirata não começa logo depois de chegar perto de uma ilha.")]
        public float respiroNaIlha = 180f;
        [Tooltip("Avião e navio nunca começam com menos que isto entre um e outro.")]
        public float intervaloEntreEncontros = 180f;
        public float danoMordidaJogador = 15f;
        public int golpesParaEspantar = 3;
        public float tempoFugindo = 45f;
        public float vidaTubarao = 100f;
        public float danoLanca = 25f;
        [Tooltip("Segundos até um novo tubarão aparecer depois que um morre.")]
        public float tempoRenascerTubarao = 150f;

        private static Balanceamento atual;

        /// <summary>O balanceamento em uso. Se o asset não existir, usa os valores padrão.</summary>
        public static Balanceamento Atual
        {
            get
            {
                if (atual == null)
                {
                    atual = Resources.Load<Balanceamento>("Balanceamento");
                    if (atual == null) atual = CreateInstance<Balanceamento>();
                }
                return atual;
            }
        }
    }
}
