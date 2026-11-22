using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos
{
    /// <summary>
    /// O tubarão circula a jangada. De tempos em tempos escolhe uma fundação da borda
    /// e morde até destruí-la. Golpes de lança tiram vida: alguns golpes espantam,
    /// e com a vida zerada ele morre, solta carne e outro aparece depois de um tempo.
    /// Se o jogador estiver nadando por perto, ele vai atrás.
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class Tubarao : MonoBehaviour
    {
        private enum Estado { Circulando, IndoAtacar, Atacando, Fugindo, Cacando, Morto }

        [SerializeField] private Jangada jangada;
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private float raioCirculo = 9f;
        [SerializeField] private float velocidade = 3.2f;
        [SerializeField] private float velocidadeAtaque = 4.5f;
        [SerializeField] private float profundidade = 0.35f;

        private Estado estado;
        private float angulo;
        private Vector2Int alvo;
        private float relogioMordida;
        private float relogio;
        private int golpes;
        private float vida;
        private Vector3 direcaoFuga;
        private float piscar;

        private Transform corpo;
        private readonly List<MeshRenderer> partes = new List<MeshRenderer>();
        private readonly List<Material> materiaisOriginais = new List<Material>();

        /// <summary>true enquanto está mordendo a jangada (a HUD mostra o alerta).</summary>
        public bool MordendoJangada => estado == Estado.Atacando;

        private void Awake()
        {
            MontarVisual();
            vida = Balanceamento.Atual.vidaTubarao;
        }

        private void Start()
        {
            angulo = Random.value * 360f;
            transform.position = PontoDoCirculo();

            // Se o save diz que o tubarão estava morto, ele continua morto até a hora de voltar.
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado.tubaraoRenasceEm >= 0f)
            {
                estado = Estado.Morto;
                corpo.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;

            EstadoJogo e = partida.Estado;
            Balanceamento b = Balanceamento.Atual;
            float dt = Time.deltaTime;

            if (estado == Estado.Morto)
            {
                if (e.tempoDeJogo >= e.tubaraoRenasceEm) Renascer();
                return;
            }

            if (estado != Estado.Fugindo && estado != Estado.Cacando && JogadorNadandoPerto(18f))
            {
                estado = Estado.Cacando;
                relogioMordida = 1f;
            }

            switch (estado)
            {
                case Estado.Circulando:
                    angulo += velocidade / raioCirculo * Mathf.Rad2Deg * dt;
                    MoverPara(PontoDoCirculo(), velocidade * 1.6f, dt);
                    if (e.tempoDeJogo >= e.proximoAtaqueTubarao && jangada.QuantidadeFundacoes > 1) EscolherAlvo();
                    break;

                case Estado.IndoAtacar:
                    if (!AlvoAindaValido())
                    {
                        Voltar();
                        break;
                    }
                    if (MoverPara(PontoDeAtaque(), velocidadeAtaque, dt) < 0.4f)
                    {
                        estado = Estado.Atacando;
                        relogioMordida = 1f;
                        Respingos.Em(NaSuperficie(transform.position), 1.5f);
                        partida.Avisar(Textos.T("aviso.tubarao"));
                    }
                    break;

                case Estado.Atacando:
                    if (!AlvoAindaValido())
                    {
                        Voltar();
                        break;
                    }
                    transform.position = PontoDeAtaque();
                    OlharPara(jangada.PosicaoMundo(alvo) - transform.position, dt);
                    relogioMordida -= dt;
                    if (relogioMordida <= 0f)
                    {
                        relogioMordida = 2.5f;
                        jangada.DanificarFundacao(alvo, b.danoMordidaJangada);
                    }
                    break;

                case Estado.Fugindo:
                    relogio -= dt;
                    MoverPara(transform.position + direcaoFuga * 5f, velocidadeAtaque, dt);
                    if (relogio <= 0f)
                    {
                        estado = Estado.Circulando;
                        golpes = 0;
                        vida = Mathf.Min(b.vidaTubarao, vida + b.vidaTubarao * 0.3f);
                    }
                    break;

                case Estado.Cacando:
                    if (!JogadorNadandoPerto(25f))
                    {
                        estado = Estado.Circulando;
                        break;
                    }
                    float distancia = MoverPara(jogador.transform.position, velocidadeAtaque + 0.5f, dt);
                    relogioMordida -= dt;
                    if (distancia < 1.6f && relogioMordida <= 0f)
                    {
                        relogioMordida = 1.5f;
                        partida.DanoNoJogador(b.danoMordidaJogador, Textos.T("aviso.mordida"));
                    }
                    break;
            }

            // Fica na superfície, com a barbatana para fora.
            Vector3 posicao = transform.position;
            posicao.y = AlturaAgua(posicao) - profundidade;
            transform.position = posicao;

            AnimarNado();
        }

        private void EscolherAlvo()
        {
            // Prefere as fundações da borda (com menos vizinhas).
            int menor = int.MaxValue;
            var candidatas = new List<Vector2Int>();
            foreach (CelulaJangada celula in jangada.Dados.celulas)
            {
                var posicao = new Vector2Int(celula.x, celula.z);
                int vizinhas = jangada.QuantidadeVizinhas(posicao);
                if (vizinhas < menor)
                {
                    menor = vizinhas;
                    candidatas.Clear();
                }
                if (vizinhas == menor) candidatas.Add(posicao);
            }
            if (candidatas.Count == 0) return;

            alvo = candidatas[Random.Range(0, candidatas.Count)];
            estado = Estado.IndoAtacar;
        }

        /// <summary>
        /// A fundação mirada ainda existe e pode ser mordida? A última fundação nunca some
        /// (ver Jangada.DanificarFundacao), então com uma só o tubarão desiste e volta a circular.
        /// </summary>
        private bool AlvoAindaValido() => jangada.Ocupada(alvo) && jangada.QuantidadeFundacoes > 1;

        private void Voltar()
        {
            estado = Estado.Circulando;
            Agendar(0f);
        }

        private void Agendar(float extra)
        {
            Balanceamento b = Balanceamento.Atual;
            EstadoJogo e = Partida.Instancia.Estado;
            e.proximoAtaqueTubarao = e.tempoDeJogo + extra + Random.Range(b.intervaloAtaqueMinimo, b.intervaloAtaqueMaximo);
        }

        /// <summary>O jogador está mirando no tubarão e perto o bastante para acertar?</summary>
        public bool PodeSerAtingido(Transform origem, float alcance)
        {
            if (estado == Estado.Fugindo || estado == Estado.Morto) return false;
            Vector3 paraTubarao = transform.position - origem.position;
            return paraTubarao.magnitude < alcance && Vector3.Angle(origem.forward, paraTubarao) < 40f;
        }

        public void Atingir()
        {
            Partida partida = Partida.Instancia;
            Balanceamento b = Balanceamento.Atual;
            golpes++;
            vida -= b.danoLanca;
            Respingos.Em(NaSuperficie(transform.position), 1.2f);
            piscar = 0.25f;

            if (vida <= 0f)
            {
                Morrer();
                return;
            }
            if (golpes < b.golpesParaEspantar) return;

            estado = Estado.Fugindo;
            relogio = b.tempoFugindo;
            direcaoFuga = transform.position - jangada.CentroMundo;
            direcaoFuga.y = 0f;
            direcaoFuga = direcaoFuga.sqrMagnitude > 0.01f ? direcaoFuga.normalized : Vector3.forward;
            partida.Estado.ataquesRepelidos++;
            Agendar(b.tempoFugindo);
            partida.Avisar(Textos.T("aviso.tubarao_fugiu"));
        }

        private static Vector3 NaSuperficie(Vector3 ponto)
        {
            if (Ondas.Instancia != null) ponto.y = Ondas.Instancia.AlturaEm(ponto);
            return ponto;
        }

        private void Morrer()
        {
            Partida partida = Partida.Instancia;
            Balanceamento b = Balanceamento.Atual;

            // Solta carne boiando onde morreu.
            ItemDefinicao carne = BancoItens.Item("carne_tubarao");
            if (carne != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector3 posicao = transform.position + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                    posicao.y = 0f;
                    ItemFlutuante.Criar(carne, posicao);
                }
            }

            estado = Estado.Morto;
            partida.Estado.tubaraoRenasceEm = partida.Estado.tempoDeJogo + b.tempoRenascerTubarao; // vai pro save
            corpo.gameObject.SetActive(false);
            partida.Estado.ataquesRepelidos++;
            Agendar(b.tempoRenascerTubarao);
            partida.Avisar(Textos.T("aviso.tubarao_morto"));
        }

        private void Renascer()
        {
            vida = Balanceamento.Atual.vidaTubarao;
            golpes = 0;
            angulo = Random.value * 360f;
            Vector3 longe = jangada.CentroMundo + Quaternion.Euler(0f, angulo, 0f) * Vector3.forward * 45f;
            transform.position = longe;
            corpo.gameObject.SetActive(true);
            estado = Estado.Circulando;
            Partida.Instancia.Estado.tubaraoRenasceEm = -1f;
        }

        // ---------- Movimento ----------

        private Vector3 PontoDoCirculo()
        {
            Vector3 centro = jangada.CentroMundo;
            float rad = angulo * Mathf.Deg2Rad;
            return centro + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * raioCirculo;
        }

        private Vector3 PontoDeAtaque()
        {
            Vector3 fundacao = jangada.PosicaoMundo(alvo);
            Vector3 paraFora = fundacao - jangada.CentroMundo;
            paraFora.y = 0f;
            if (paraFora.sqrMagnitude < 0.01f) paraFora = jangada.transform.forward;
            return fundacao + paraFora.normalized * (jangada.TamanhoCelula * 0.5f + 0.7f);
        }

        /// <summary>Anda em direção ao destino (no plano) e devolve a distância que faltava.</summary>
        private float MoverPara(Vector3 destino, float rapidez, float dt)
        {
            Vector3 diferenca = destino - transform.position;
            diferenca.y = 0f;
            float distancia = diferenca.magnitude;
            if (distancia > 0.001f)
            {
                transform.position += diferenca / distancia * Mathf.Min(distancia, rapidez * dt);
                OlharPara(diferenca, dt);
            }
            return distancia;
        }

        private void OlharPara(Vector3 direcao, float dt)
        {
            direcao.y = 0f;
            if (direcao.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direcao), 1f - Mathf.Exp(-5f * dt));
        }

        private bool JogadorNadandoPerto(float distancia)
        {
            if (jogador == null || !jogador.Nadando) return false;
            Vector3 diferenca = jogador.transform.position - transform.position;
            diferenca.y = 0f;
            return diferenca.magnitude < distancia;
        }

        private static float AlturaAgua(Vector3 ponto) => Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(ponto) : 0f;

        // ---------- Visual ----------

        private MaterialPropertyBlock blocoPiscar;
        private bool piscando;

        private void MontarVisual()
        {
            corpo = new GameObject("Corpo").transform;
            corpo.SetParent(transform, false);

            // P4-05: tubarão modelado no Blender (corpo ondula pelo Jogo/Toon); sem ele, as primitivas.
            var modelo = Resources.Load<GameObject>("Modelos/Personagens/Tubarao");
            if (modelo != null)
            {
                GameObject novo = Instantiate(modelo, corpo, false);
                foreach (MeshRenderer desenho in novo.GetComponentsInChildren<MeshRenderer>())
                {
                    partes.Add(desenho);
                    materiaisOriginais.Add(desenho.sharedMaterial);
                }
                return;
            }

            var cinza = new Color(0.48f, 0.55f, 0.62f);
            var barriga = new Color(0.9f, 0.92f, 0.95f);
            Adicionar(FabricaVisual.Parte(PrimitiveType.Capsule, corpo, Vector3.zero, new Vector3(0.7f, 1.3f, 0.62f), cinza, new Vector3(90f, 0f, 0f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Capsule, corpo, new Vector3(0f, -0.1f, 0.1f), new Vector3(0.58f, 1.1f, 0.48f), barriga, new Vector3(90f, 0f, 0f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Cube, corpo, new Vector3(0f, 0.48f, 0.05f), new Vector3(0.08f, 0.62f, 0.45f), cinza, new Vector3(-30f, 0f, 0f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Cube, corpo, new Vector3(0f, 0.25f, -1.35f), new Vector3(0.07f, 0.6f, 0.3f), cinza, new Vector3(-35f, 0f, 0f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Cube, corpo, new Vector3(0f, -0.15f, -1.3f), new Vector3(0.07f, 0.45f, 0.28f), cinza, new Vector3(35f, 0f, 0f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Cube, corpo, new Vector3(0.38f, -0.15f, 0.25f), new Vector3(0.5f, 0.05f, 0.25f), cinza, new Vector3(0f, -30f, -20f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Cube, corpo, new Vector3(-0.38f, -0.15f, 0.25f), new Vector3(0.5f, 0.05f, 0.25f), cinza, new Vector3(0f, 30f, 20f)));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Sphere, corpo, new Vector3(0.24f, 0.1f, 0.95f), Vector3.one * 0.1f, Color.black));
            Adicionar(FabricaVisual.Parte(PrimitiveType.Sphere, corpo, new Vector3(-0.24f, 0.1f, 0.95f), Vector3.one * 0.1f, Color.black));
        }

        private void Adicionar(GameObject parte)
        {
            var desenho = parte.GetComponent<MeshRenderer>();
            partes.Add(desenho);
            materiaisOriginais.Add(desenho.sharedMaterial);
        }

        private void AnimarNado()
        {
            float rapidez = estado == Estado.Circulando ? 4f : 8f;
            corpo.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * rapidez) * 8f, 0f);

            if (piscar > 0f || piscando)
            {
                piscar -= Time.deltaTime;
                bool ligado = piscar > 0f;
                if (ligado != piscando)
                {
                    // Cor por bloco de propriedades: o material (e a ondulação do Jogo/Toon) continua o mesmo.
                    piscando = ligado;
                    if (blocoPiscar == null) blocoPiscar = new MaterialPropertyBlock();
                    blocoPiscar.Clear();
                    if (ligado) blocoPiscar.SetColor("_BaseColor", new Color(1f, 0.45f, 0.45f));
                    for (int i = 0; i < partes.Count; i++) partes[i].SetPropertyBlock(ligado ? blocoPiscar : null);
                }
            }
        }
    }
}
