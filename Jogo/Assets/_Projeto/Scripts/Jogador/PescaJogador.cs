using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Pesca com vara: segurar o botão carrega, soltar lança a boia. Depois de um tempo
    /// o peixe morde (a boia afunda e o celular vibra): tocar no botão a tempo fisga o peixe.
    /// Tocar antes da mordida recolhe a linha vazia.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class PescaJogador : MonoBehaviour
    {
        private enum Estado { Guardada, Carregando, Voando, Esperando, Fisgado }

        [SerializeField] private JogadorControle jogador;
        [SerializeField] private FerramentasJogador ferramentas;
        [SerializeField] private Transform mao;
        [SerializeField] private float forcaMinima = 4f;
        [SerializeField] private float forcaMaxima = 11f;
        [SerializeField] private float tempoCarga = 1f;
        [SerializeField] private float distanciaMaxima = 22f;

        private Estado estado;
        private float forca;
        private Vector3 posicao;
        private Vector3 velocidade;
        private float relogio;
        private Transform boia;
        private LineRenderer linha;

        public bool Carregando => estado == Estado.Carregando;
        public float Forca => estado == Estado.Carregando ? forca : 0f;
        public bool Fisgado => estado == Estado.Fisgado;
        public bool Fora => estado == Estado.Voando || estado == Estado.Esperando || estado == Estado.Fisgado;

        private void Awake()
        {
            OrigemFlutuante.Recentrou += AoRecentrar;
            if (jogador == null) jogador = GetComponent<JogadorControle>();
            if (ferramentas == null) ferramentas = GetComponent<FerramentasJogador>();
            if (mao == null) mao = jogador.Cabeca.Find("Mao");

            var objetoBoia = new GameObject("Boia de pesca");
            boia = objetoBoia.transform;
            FabricaVisual.Parte(PrimitiveType.Sphere, boia, Vector3.zero, Vector3.one * 0.14f, new Color(0.95f, 0.2f, 0.18f));
            FabricaVisual.Parte(PrimitiveType.Sphere, boia, new Vector3(0f, 0.05f, 0f), new Vector3(0.12f, 0.06f, 0.12f), Color.white);

            linha = objetoBoia.AddComponent<LineRenderer>();
            linha.positionCount = 2;
            linha.startWidth = linha.endWidth = 0.01f;
            linha.sharedMaterial = FabricaVisual.MaterialSemLuz(new Color(0.95f, 0.95f, 0.95f));
            linha.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            AtualizarVisual();
        }

        // Continua inscrito mesmo desabilitado: preserva também um arremesso pausado.
        private void OnDestroy() => OrigemFlutuante.Recentrou -= AoRecentrar;

        private void AoRecentrar(Vector3 deslocamento) => posicao += deslocamento;

        public void Cancelar()
        {
            estado = Estado.Guardada;
            if (boia != null) AtualizarVisual();
        }

        private void OnDisable() => Cancelar();

        private void Update()
        {
            if (Entrada.AcaoBloqueada || ferramentas == null || ferramentas.Acao != AcaoPrincipal.Vara)
            {
                if (estado != Estado.Guardada) Cancelar();
                return;
            }

            Balanceamento b = Balanceamento.Atual;
            float dt = Time.deltaTime;

            switch (estado)
            {
                case Estado.Guardada:
                    if (Entrada.AcaoPrincipalApertou && !jogador.Nadando)
                    {
                        estado = Estado.Carregando;
                        forca = 0f;
                    }
                    break;

                case Estado.Carregando:
                    forca = Mathf.Min(1f, forca + dt / tempoCarga);
                    if (Entrada.AcaoPrincipalSoltou) Lancar();
                    break;

                case Estado.Voando:
                    velocidade.y += -12f * dt;
                    posicao += velocidade * dt;
                    float agua = AlturaAgua(posicao);
                    if (posicao.y <= agua)
                    {
                        posicao.y = agua;
                        estado = Estado.Esperando;
                        Respingos.Em(posicao, 0.3f);
                        relogio = Random.Range(b.pescaEsperaMinima, b.pescaEsperaMaxima);
                    }
                    break;

                case Estado.Esperando:
                    posicao.y = AlturaAgua(posicao) + Mathf.Sin(Time.time * 2f) * 0.02f;
                    if (Entrada.AcaoPrincipalApertou || LongeDemais())
                    {
                        Cancelar(); // recolheu antes da hora
                        break;
                    }
                    relogio -= dt;
                    if (relogio <= 0f)
                    {
                        estado = Estado.Fisgado;
                        relogio = b.janelaFisgar;
                        Vibrar();
                    }
                    break;

                case Estado.Fisgado:
                    posicao.y = AlturaAgua(posicao) - 0.12f + Mathf.Sin(Time.time * 30f) * 0.04f;
                    if (Entrada.AcaoPrincipalApertou)
                    {
                        if (Partida.Instancia.PodeColetar("peixe_cru", 1))
                        {
                            Partida.Instancia.Dar("peixe_cru", 1);
                            Partida.Instancia.GastarUso("vara");
                        }
                        else Partida.Instancia.Avisar(Textos.T("hud.mochila_cheia"));
                        Cancelar();
                        break;
                    }
                    relogio -= dt;
                    if (relogio <= 0f)
                    {
                        estado = Estado.Esperando;
                        relogio = Random.Range(b.pescaEsperaMinima, b.pescaEsperaMaxima);
                        Partida.Instancia.Avisar(Textos.T("aviso.peixe_escapou"));
                    }
                    break;
            }

            AtualizarVisual();
        }

        private void Lancar()
        {
            Vector3 mira = jogador.Cabeca.forward;
            Vector3 horizontal = new Vector3(mira.x, 0f, mira.z).normalized;
            float elevacao = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(mira.y, -1f, 1f)) * Mathf.Rad2Deg + 20f, 0f, 55f) * Mathf.Deg2Rad;
            Vector3 direcao = horizontal * Mathf.Cos(elevacao) + Vector3.up * Mathf.Sin(elevacao);

            posicao = mao.position + jogador.Cabeca.forward * 0.6f;
            velocidade = direcao * Mathf.Lerp(forcaMinima, forcaMaxima, forca);
            estado = Estado.Voando;
        }

        private bool LongeDemais()
        {
            Vector3 diferenca = posicao - mao.position;
            diferenca.y = 0f;
            return diferenca.magnitude > distanciaMaxima;
        }

        private void AtualizarVisual()
        {
            bool visivel = Fora;
            boia.gameObject.SetActive(visivel);
            if (!visivel) return;
            boia.position = posicao;
            Vector3 ponta = mao.position + jogador.Cabeca.forward * 0.75f + jogador.Cabeca.up * 0.35f;
            linha.SetPosition(0, ponta);
            linha.SetPosition(1, posicao);
        }

        private static float AlturaAgua(Vector3 ponto) => Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(ponto) : 0f;

        private static void Vibrar()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
