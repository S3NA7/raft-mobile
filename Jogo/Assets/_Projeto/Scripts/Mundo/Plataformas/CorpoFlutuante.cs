using Jogo.Core;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Faz qualquer casco boiar nas ondas (E9): 5 leituras de <see cref="Ondas.AlturaEm"/>, amortecidas, com a
    /// mesma conta da jangada (<see cref="CalculoFlutuacao"/>). Quem controla o barco só diz a posição no plano e
    /// o rumo (<see cref="Mover"/>); este componente cuida da altura e do balanço. Sem física.
    /// Roda antes do jogador (50), para ele andar no convés já na posição deste quadro.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class CorpoFlutuante : MonoBehaviour
    {
        [SerializeField] private float meiaLargura = 2.2f;
        [SerializeField] private float meioComprimento = 6f;
        [Tooltip("Quanto a origem (linha d'água) fica acima da média das ondas, em metros.")]
        [SerializeField] private float alturaSobreAgua = 0f;
        [SerializeField, Range(0f, 1f)] private float intensidadeBalanco = 0.45f;
        [SerializeField, Range(0f, 30f)] private float inclinacaoMaxima = 6f;
        [SerializeField, Min(0.1f)] private float suavizacao = 2f;

        private Vector3 posicaoPlano;
        private float rumo;
        private float inclinacaoX, inclinacaoZ; // amortecidas (o rumo não: quem dirige já suaviza)
        private bool primeiroQuadro = true;

        /// <summary>Metros abaixo da linha d'água (afundando) e inclinação extra em graus (adernar).</summary>
        public float Afundamento { get; set; }
        public float AdernarX { get; set; }
        public float AdernarZ { get; set; }

        public float Rumo => rumo;
        public Vector3 PosicaoPlano => posicaoPlano;

        public void Configurar(float novaMeiaLargura, float novoMeioComprimento, float sobreAgua)
        {
            meiaLargura = novaMeiaLargura;
            meioComprimento = novoMeioComprimento;
            alturaSobreAgua = sobreAgua;
        }

        /// <summary>Posição no plano (y é ignorado) e rumo em graus. Chamado por quem dirige o barco.</summary>
        public void Mover(Vector3 posicao, float novoRumo)
        {
            posicaoPlano = new Vector3(posicao.x, 0f, posicao.z);
            rumo = novoRumo;
        }

        /// <summary>Coloca o barco já na onda (ao criar ou carregar o save), sem suavizar.</summary>
        public void Teleportar(Vector3 posicao, float novoRumo)
        {
            Mover(posicao, novoRumo);
            primeiroQuadro = true;
            transform.SetPositionAndRotation(new Vector3(posicao.x, transform.position.y, posicao.z), Quaternion.Euler(0f, rumo, 0f));
        }

        private void Awake()
        {
            posicaoPlano = transform.position;
            posicaoPlano.y = 0f;
            rumo = transform.eulerAngles.y;
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;
        private void OnDisable() => OrigemFlutuante.Recentrou -= AoRecentrar;

        // A raiz já foi deslocada pela OrigemFlutuante; a posição pedida acompanha.
        private void AoRecentrar(Vector3 deslocamento) => posicaoPlano += new Vector3(deslocamento.x, 0f, deslocamento.z);

        private void Update()
        {
            Ondas ondas = Ondas.Instancia;
            if (ondas == null) return;
            float dt = Time.deltaTime;

            Quaternion giro = Quaternion.Euler(0f, rumo, 0f);
            Vector3 centro = new Vector3(posicaoPlano.x, transform.position.y, posicaoPlano.z);
            Vector3 lado = giro * Vector3.right * meiaLargura;
            Vector3 frente = giro * Vector3.forward * meioComprimento;
            ResultadoFlutuacao r = CalculoFlutuacao.Calcular(
                ondas.AlturaEm(centro), ondas.AlturaEm(centro + lado), ondas.AlturaEm(centro - lado),
                ondas.AlturaEm(centro + frente), ondas.AlturaEm(centro - frente),
                meiaLargura, meioComprimento, alturaSobreAgua, intensidadeBalanco, inclinacaoMaxima);

            float fator = CalculoFlutuacao.Fator(suavizacao, dt, primeiroQuadro);
            primeiroQuadro = false;
            inclinacaoX = Mathf.Lerp(inclinacaoX, r.inclinacaoX + AdernarX, fator);
            inclinacaoZ = Mathf.Lerp(inclinacaoZ, r.inclinacaoZ + AdernarZ, fator);
            float y = Mathf.Lerp(transform.position.y, r.altura - Afundamento, fator);
            // XZ e rumo seguem direto (o NavioPirata e a prancha usam o mesmo rumo); altura e balanço amortecidos.
            transform.SetPositionAndRotation(new Vector3(posicaoPlano.x, y, posicaoPlano.z), giro * Quaternion.Euler(inclinacaoX, 0f, inclinacaoZ));
        }
    }
}
