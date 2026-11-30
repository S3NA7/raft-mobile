using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// O gancho: segurar o botão carrega a força, soltar lança na direção da mira
    /// (com uma ajudinha para acertar o entulho mais próximo da mira). Depois que cai
    /// na água, segurar o mesmo botão recolhe. O que encostar no gancho vem junto.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class GanchoJogador : MonoBehaviour
    {
        private enum Estado { Guardado, Carregando, Voando, NaAgua }

        [SerializeField] private JogadorControle jogador;
        [SerializeField] private Transform mao;
        [SerializeField] private FerramentasJogador ferramentas;

        [Header("Arremesso")]
        [SerializeField] private float forcaMinima = 5f;
        [SerializeField] private float forcaMaxima = 15f;
        [SerializeField] private float tempoCarga = 1f;
        [SerializeField] private float gravidade = -14f;

        [Header("Recolher e pegar")]
        [SerializeField] private float velocidadeRecolher = 6f;
        [SerializeField] private float raioPegar = 1.1f;
        [SerializeField] private float distanciaMaxima = 30f;

        [Header("Mira assistida")]
        [SerializeField] private float alcanceAssistencia = 16f;
        [SerializeField] private float anguloAssistencia = 12f;
        [SerializeField, Range(0f, 1f)] private float intensidadeAssistencia = 0.6f;

        private const int PontosCorda = 12;
        private static readonly Color CorCorda = new Color(0.84f, 0.73f, 0.50f);

        private struct ItemPulando
        {
            public ItemFlutuante item;
            public Vector3 inicio;
            public Vector3 escalaOriginal;
            public Vector3 velocidadeGiro;
            public float atraso;
            public float tempo;
            public float duracao;
            public float alturaArco;
            public float desvioLateral;
        }

        private Estado estado;
        private float forca;
        private Vector3 posicao;
        private Vector3 velocidade;
        private Transform ponta;
        private LineRenderer corda;
        private readonly Vector3[] pontosCorda = new Vector3[PontosCorda];
        private float folgaCorda;
        private bool cordaVisivel;
        private readonly List<ItemFlutuante> presos = new List<ItemFlutuante>();
        private readonly List<ItemPulando> pulando = new List<ItemPulando>(8);
        private AnimacaoMao animacaoMao;

        public bool Carregando => estado == Estado.Carregando;
        public float Forca => estado == Estado.Carregando ? forca : 0f;
        public bool Fora => estado == Estado.Voando || estado == Estado.NaAgua;

        private void Awake()
        {
            OrigemFlutuante.Recentrou += AoRecentrar;
            if (ferramentas == null) ferramentas = GetComponent<FerramentasJogador>();
            if (mao != null) animacaoMao = mao.GetComponent<AnimacaoMao>();
            var objetoPonta = new GameObject("Ponta do gancho");
            ponta = objetoPonta.transform;
            FabricaVisual.Parte(PrimitiveType.Sphere, ponta, Vector3.zero, Vector3.one * 0.18f, new Color(0.3f, 0.3f, 0.33f));
            FabricaVisual.Parte(PrimitiveType.Cube, ponta, new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.18f, 0.05f), new Color(0.3f, 0.3f, 0.33f));

            corda = objetoPonta.AddComponent<LineRenderer>();
            corda.positionCount = PontosCorda;
            corda.startWidth = 0.022f;
            corda.endWidth = 0.026f;
            corda.numCapVertices = 2;
            corda.numCornerVertices = 2;
            corda.sharedMaterial = FabricaVisual.MaterialSemLuz(CorCorda);
            corda.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            corda.receiveShadows = false;
            corda.useWorldSpace = true;

            AtualizarVisual();
        }

        // Continua inscrito mesmo desabilitado: a posição guardada também precisa acompanhar o mundo.
        private void OnDestroy()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            ConcluirPulandoImediatamente();
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            posicao += deslocamento;
            for (int i = 0; i < pulando.Count; i++)
            {
                ItemPulando p = pulando[i];
                p.inicio += deslocamento;
                pulando[i] = p;
            }
        }

        public void Cancelar()
        {
            if (estado != Estado.Guardado) Recolher(false);
            ConcluirPulandoImediatamente();
            if (ponta != null) AtualizarVisual();
        }

        private void OnDisable() => Cancelar();

        private void Update()
        {
            if (Entrada.AcaoBloqueada) { Cancelar(); return; }
            float dt = Time.deltaTime;
            AtualizarPulando(dt);

            // Outra ferramenta na mão: o gancho volta (com o que tiver pego).
            if (ferramentas != null && ferramentas.Acao != AcaoPrincipal.Gancho)
            {
                if (estado != Estado.Guardado)
                {
                    bool perto = mao != null && (mao.position - posicao).sqrMagnitude <= 25f;
                    Recolher(perto);
                }
                AtualizarVisual();
                return;
            }

            switch (estado)
            {
                case Estado.Guardado:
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
                    velocidade.y += gravidade * dt;
                    posicao += velocidade * dt;
                    float aguaVoo = AlturaAgua(posicao);
                    if (posicao.y <= aguaVoo)
                    {
                        posicao.y = aguaVoo;
                        estado = Estado.NaAgua;
                        Respingos.Em(posicao, 0.6f);
                    }
                    PegarItens();
                    break;

                case Estado.NaAgua:
                    posicao.y = AlturaAgua(posicao);
                    Vector3 paraMao = mao.position - posicao;
                    paraMao.y = 0f;
                    if (paraMao.magnitude > distanciaMaxima)
                    {
                        Recolher(false);
                        break;
                    }
                    if (Entrada.AcaoPrincipalSegurando)
                    {
                        if (paraMao.magnitude < 1.6f)
                        {
                            Recolher(true);
                            break;
                        }
                        posicao += paraMao.normalized * velocidadeRecolher * dt;
                    }
                    PegarItens();
                    break;
            }

            MoverPresos();
            AtualizarVisual();
        }

        private void Lancar()
        {
            Vector3 mira = Assistencia(jogador.Cabeca.forward);
            Vector3 horizontal = new Vector3(mira.x, 0f, mira.z).normalized;
            float elevacao = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(mira.y, -1f, 1f)) * Mathf.Rad2Deg + 15f, -10f, 55f) * Mathf.Deg2Rad;
            Vector3 direcao = horizontal * Mathf.Cos(elevacao) + Vector3.up * Mathf.Sin(elevacao);

            posicao = mao.position;
            velocidade = direcao * Mathf.Lerp(forcaMinima, forcaMaxima, forca);
            estado = Estado.Voando;
        }

        /// <summary>Puxa um pouco a mira para o entulho mais próximo dela.</summary>
        private Vector3 Assistencia(Vector3 mira)
        {
            Vector3 horizontal = new Vector3(mira.x, 0f, mira.z);
            if (horizontal.sqrMagnitude < 0.001f) return mira;

            ItemFlutuante melhor = null;
            float menorAngulo = anguloAssistencia;
            foreach (ItemFlutuante item in ItemFlutuante.Todos)
            {
                if (item.Preso || !item.Boiando) continue;
                Vector3 paraItem = item.transform.position - jogador.Cabeca.position;
                paraItem.y = 0f;
                if (paraItem.magnitude > alcanceAssistencia) continue;
                float angulo = Vector3.Angle(horizontal, paraItem);
                if (angulo < menorAngulo)
                {
                    menorAngulo = angulo;
                    melhor = item;
                }
            }
            if (melhor == null) return mira;

            Vector3 alvo = melhor.transform.position - jogador.Cabeca.position;
            alvo.y = 0f;
            Vector3 novaHorizontal = Vector3.Slerp(horizontal.normalized, alvo.normalized, intensidadeAssistencia) * horizontal.magnitude;
            return new Vector3(novaHorizontal.x, mira.y, novaHorizontal.z).normalized;
        }

        private void PegarItens()
        {
            foreach (ItemFlutuante item in ItemFlutuante.Todos)
            {
                if (item.Preso || !item.Boiando) continue;
                if ((item.transform.position - posicao).sqrMagnitude < raioPegar * raioPegar)
                {
                    item.Preso = true;
                    presos.Add(item);
                    Respingos.Em(item.transform.position, 0.3f); // P7-03: respingo ao fisgar da água
                }
            }
        }

        private void MoverPresos()
        {
            for (int i = presos.Count - 1; i >= 0; i--)
            {
                if (presos[i] == null || !presos[i].gameObject.activeInHierarchy)
                {
                    presos.RemoveAt(i);
                    continue;
                }
                presos[i].transform.position = posicao + new Vector3(0f, 0.05f + i * 0.12f, 0f);
            }
        }

        private void Recolher(bool animarPulo = false)
        {
            Partida partida = Partida.Instancia;
            bool podeAnimar = animarPulo && mao != null;
            int indice = 0;

            for (int i = 0; i < presos.Count; i++)
            {
                ItemFlutuante item = presos[i];
                if (item == null || !item.gameObject.activeInHierarchy) continue;

                string idItem = item.Definicao != null ? item.Definicao.id : null;
                Vector3 posItem = item.transform.position;
                if (partida != null && idItem != null && !partida.PodeColetar(idItem, item.Quantidade))
                {
                    item.Preso = false; // volta a boiar onde está
                    partida.Avisar(Textos.T("hud.mochila_cheia"));
                    continue;
                }

                // A coleta pertence ao jogo; o pulo pendente é somente visual.
                if (partida != null) partida.Coletar(item.Definicao, item.Quantidade);

                if (podeAnimar)
                {
                    // P7-03: respingo ao sair da água e folhas se for planta/folha.
                    EfeitosColeta.AoColetar(idItem, posItem, true);

                    // P7-02: o item pula até a mão, já registrado na mochila.
                    int resto = indice % 3;
                    float desvio = resto == 0 ? 0f : (resto == 1 ? 0.14f : -0.14f);
                    pulando.Add(new ItemPulando
                    {
                        item = item,
                        inicio = posItem,
                        escalaOriginal = item.transform.localScale,
                        velocidadeGiro = new Vector3(170f, 300f, 130f),
                        atraso = indice * 0.045f,
                        tempo = 0f,
                        duracao = 0.26f,
                        alturaArco = 0.45f + resto * 0.07f,
                        desvioLateral = desvio,
                    });
                    indice++;
                }
                else
                {
                    item.Devolver(); // volta para o pool
                }
            }

            presos.Clear();
            estado = Estado.Guardado;
        }

        private void AtualizarPulando(float dt)
        {
            if (pulando.Count == 0) return;

            Transform cabeca = jogador != null ? jogador.Cabeca : null;
            Vector3 destino = mao != null
                ? mao.position
                : (cabeca != null ? cabeca.position + cabeca.forward * 0.45f - cabeca.up * 0.2f : transform.position);
            Vector3 direita = cabeca != null ? cabeca.right : Vector3.right;
            for (int i = pulando.Count - 1; i >= 0; i--)
            {
                ItemPulando p = pulando[i];
                if (p.item == null || !p.item.gameObject.activeInHierarchy)
                {
                    pulando.RemoveAt(i);
                    continue;
                }

                if (p.atraso > 0f)
                {
                    p.atraso -= dt;
                    pulando[i] = p;
                    continue;
                }

                p.tempo += dt;
                float t = Mathf.Clamp01(p.tempo / p.duracao);
                float u = 1f - (1f - t) * (1f - t); // arranque vivo saindo da água
                float arco = 4f * t * (1f - t);

                Vector3 pos = Vector3.Lerp(p.inicio, destino, u);
                pos.y += arco * p.alturaArco;
                pos += direita * (arco * p.desvioLateral);
                p.item.transform.position = pos;
                p.item.transform.Rotate(p.velocidadeGiro * dt, Space.Self);

                float escala = t < 0.55f ? 1f : Mathf.Lerp(1f, 0.22f, (t - 0.55f) / 0.45f);
                p.item.transform.localScale = p.escalaOriginal * escala;

                if (t >= 1f)
                {
                    // Restaura a escala antes de devolver ao pool.
                    p.item.transform.localScale = p.escalaOriginal;
                    p.item.Devolver();
                    if (animacaoMao != null) animacaoMao.ReceberItem();
                    pulando.RemoveAt(i);
                }
                else
                {
                    pulando[i] = p;
                }
            }
        }

        private void ConcluirPulandoImediatamente()
        {
            for (int i = 0; i < pulando.Count; i++)
            {
                ItemPulando p = pulando[i];
                if (p.item == null) continue;
                p.item.transform.localScale = p.escalaOriginal;
                p.item.Devolver();
            }
            pulando.Clear();
        }

        private void AtualizarVisual()
        {
            bool visivel = Fora;
            ponta.gameObject.SetActive(visivel);
            if (!visivel)
            {
                cordaVisivel = false;
                return;
            }
            ponta.position = posicao;
            AtualizarCorda();
        }

        private void AtualizarCorda()
        {
            Vector3 inicio = mao.position;
            Vector3 fim = posicao;
            Vector3 delta = fim - inicio;
            float distancia = delta.magnitude;

            // Frouxa no voo ou boiando na água; mais esticada quando puxando de volta.
            bool puxando = estado == Estado.NaAgua && Entrada.AcaoPrincipalSegurando;
            float folgaAlvo;
            if (puxando)
            {
                folgaAlvo = Mathf.Min(distancia * 0.035f, 0.22f);
            }
            else if (estado == Estado.Voando)
            {
                folgaAlvo = Mathf.Min(distancia * 0.13f, 1.35f);
            }
            else
            {
                folgaAlvo = Mathf.Min(distancia * 0.21f, 1.9f);
            }

            if (!cordaVisivel)
            {
                folgaCorda = folgaAlvo * 0.4f;
                cordaVisivel = true;
            }
            else
            {
                float rapidez = puxando ? 12f : 5.5f;
                folgaCorda = Mathf.Lerp(folgaCorda, folgaAlvo, 1f - Mathf.Exp(-rapidez * Time.deltaTime));
            }

            Vector3 lateral = new Vector3(-delta.z, 0f, delta.x);
            float horiz = lateral.magnitude;
            lateral = horiz > 0.001f ? lateral / horiz : Vector3.right;

            float tempo = Time.time;
            float amplitudeBalanco = (puxando ? 0.012f : 0.035f + folgaCorda * 0.07f) * Mathf.Clamp01(distancia * 0.25f);
            float frequenciaBalanco = puxando ? 14f : 2.6f;
            float pisoAgua = estado == Estado.NaAgua ? fim.y - 0.18f : float.NegativeInfinity;

            float invUltimo = 1f / (PontosCorda - 1);
            for (int i = 0; i < PontosCorda; i++)
            {
                float t = i * invUltimo;
                Vector3 ponto = Vector3.Lerp(inicio, fim, t);
                // Catenária/parábola: zero nas pontas, maior queda no meio.
                float arco = 4f * t * (1f - t);
                ponto.y -= arco * folgaCorda;
                if (ponto.y < pisoAgua) ponto.y = pisoAgua;

                float balanco = Mathf.Sin(tempo * frequenciaBalanco + t * 3.4f) * amplitudeBalanco * arco;
                ponto += lateral * balanco;
                pontosCorda[i] = ponto;
            }

            corda.SetPositions(pontosCorda);
        }

        private static float AlturaAgua(Vector3 ponto)
        {
            return Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(ponto) : 0f;
        }
    }
}
