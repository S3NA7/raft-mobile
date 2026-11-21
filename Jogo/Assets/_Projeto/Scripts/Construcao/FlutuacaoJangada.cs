using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Faz a jangada boiar: lê a altura das ondas em 5 pontos (centro e os 4 lados)
    /// e ajusta altura e inclinação com suavidade. Não usa física, para ficar estável
    /// e leve no celular, e para o jogador poder andar em cima na próxima etapa.
    /// </summary>
    [RequireComponent(typeof(Jangada))]
    public class FlutuacaoJangada : MonoBehaviour
    {
        [Tooltip("Quanto o piso fica acima da água, em metros.")]
        [SerializeField] private float alturaSobreAgua = 0.08f;

        [Tooltip("0 = jangada sempre reta, 1 = acompanha toda a inclinação das ondas.")]
        [SerializeField, Range(0f, 1f)] private float intensidadeBalanco = 0.6f;

        [Tooltip("Inclinação máxima, em graus.")]
        [SerializeField, Range(0f, 30f)] private float inclinacaoMaxima = 8f;

        [Tooltip("Maior = reage mais rápido às ondas. Menor = movimento mais macio.")]
        [SerializeField, Min(0.1f)] private float suavizacao = 3f;

        [Tooltip("Correnteza que arrasta a jangada, em metros por segundo (só X e Z).")]
        [SerializeField] private Vector3 deriva = new Vector3(0.3f, 0f, 0.15f);

        private Jangada jangada;
        private float rumo; // para onde a jangada aponta (giro em volta do eixo Y), em graus
        private bool primeiroQuadro = true;

        /// <summary>Correnteza atual (metros por segundo).</summary>
        public Vector3 Deriva
        {
            get => deriva;
            set => deriva = value;
        }

        /// <summary>Com a âncora presa, a jangada para de ser levada (mas continua balançando).</summary>
        public bool Ancorada { get; set; }

        /// <summary>Velocidade real neste momento (correnteza + velas), em m/s.</summary>
        public Vector3 VelocidadeAtual { get; private set; }

        /// <summary>Usado ao carregar o save.</summary>
        public void DefinirPosicao(Vector3 posicao, float novoRumo)
        {
            rumo = novoRumo;
            transform.SetPositionAndRotation(posicao, Quaternion.Euler(0f, rumo, 0f));
            primeiroQuadro = true;
        }

        private void Awake()
        {
            jangada = GetComponent<Jangada>();
            rumo = transform.eulerAngles.y;
        }

        private void Update()
        {
            Ondas ondas = Ondas.Instancia;
            if (ondas == null) return;

            float dt = Time.deltaTime;
            Vector3 correnteza = Ancorada ? Vector3.zero : new Vector3(deriva.x, 0f, deriva.z) + jangada.ImpulsoVelas;
            correnteza.y = 0f;
            VelocidadeAtual = correnteza;
            Vector3 posicao = transform.position + correnteza * dt;
            Quaternion giro = Quaternion.Euler(0f, rumo, 0f);

            // Pontos de leitura baseados no tamanho atual da jangada.
            Rect limites = jangada.Limites;
            float meiaLargura = Mathf.Max(limites.width * 0.5f, 0.5f);
            float meioComprimento = Mathf.Max(limites.height * 0.5f, 0.5f);
            Vector3 centro = posicao + giro * new Vector3(limites.center.x, 0f, limites.center.y);
            Vector3 lado = giro * Vector3.right * meiaLargura;
            Vector3 frente = giro * Vector3.forward * meioComprimento;

            float hCentro = ondas.AlturaEm(centro);
            float hDireita = ondas.AlturaEm(centro + lado);
            float hEsquerda = ondas.AlturaEm(centro - lado);
            float hFrente = ondas.AlturaEm(centro + frente);
            float hTras = ondas.AlturaEm(centro - frente);

            // Altura: média dos pontos, com peso maior no centro.
            float alturaAlvo = (hCentro * 2f + hDireita + hEsquerda + hFrente + hTras) / 6f + alturaSobreAgua;

            // Inclinação: diferença de altura entre lados opostos.
            float anguloFrente = Mathf.Atan2(hFrente - hTras, meioComprimento * 2f) * Mathf.Rad2Deg;
            float anguloLado = Mathf.Atan2(hDireita - hEsquerda, meiaLargura * 2f) * Mathf.Rad2Deg;
            // No Unity, girar +X abaixa a frente, e girar +Z levanta o lado direito.
            float inclinacaoX = Mathf.Clamp(-anguloFrente * intensidadeBalanco, -inclinacaoMaxima, inclinacaoMaxima);
            float inclinacaoZ = Mathf.Clamp(anguloLado * intensidadeBalanco, -inclinacaoMaxima, inclinacaoMaxima);
            Quaternion rotacaoAlvo = giro * Quaternion.Euler(inclinacaoX, 0f, inclinacaoZ);

            // Suavização que não depende da taxa de quadros.
            float fator = primeiroQuadro ? 1f : 1f - Mathf.Exp(-suavizacao * dt);
            primeiroQuadro = false;

            posicao.y = Mathf.Lerp(transform.position.y, alturaAlvo, fator);
            transform.SetPositionAndRotation(posicao, Quaternion.Slerp(transform.rotation, rotacaoAlvo, fator));
        }
    }
}
