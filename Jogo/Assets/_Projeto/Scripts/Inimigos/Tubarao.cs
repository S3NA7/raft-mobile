using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Interacao;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.UI;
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
    public partial class Tubarao : MonoBehaviour, IDanificavel
    {
        private enum Estado { Circulando, PreparandoAtaque, IndoAtacar, Atacando, Recuando, Fugindo, Cacando, Morto }

        [SerializeField] private Jangada jangada;
        private ICorpoJogador jogador;
        [SerializeField, Min(1f)] private float raioCirculo = 9f;
        [SerializeField, Min(0.1f)] private float velocidade = 3.2f;
        [SerializeField, Min(0.1f)] private float velocidadeAtaque = 4.5f;
        [SerializeField, Min(0f)] private float profundidade = 0.35f;
        [SerializeField] private ConfiguracaoNadoTubarao nado;

        private Estado estado;
        private float angulo;
        private Vector2Int alvo;
        private float relogioMordida;
        private float relogio;
        private int golpes;
        private Vida vital;
        public Faccao Faccao => Faccao.Fauna;
        public bool Vivo => estado != Estado.Morto && vital != null && vital.Vivo;
        private void PrepararVida()
        {
            if (vital != null) return;
            if (!TryGetComponent(out vital)) vital = gameObject.AddComponent<Vida>();
            var b = Balanceamento.Atual;
            vital.Configurar(new EstadoVida(b.vidaTubarao, b.vidaTubarao, Faccao.Fauna, b.invencibilidadeTubarao));
            vital.Ferida += AoReceberDano;
        }
        public void ReceberDano(in Dano dano)
        {
            if (estado == Estado.Morto) return;
            PrepararVida(); vital.ReceberDano(dano);
        }
        private Vector3 direcaoFuga;
        private float piscar;
        private Vector2 ladoAtaque;
        private float velocidadeAtual;
        private float rapidezInvestida;
        private float faseOndulacao;
        private float tempoNado;
        private float sentido = 1f;
        private float sentidoDesejado = 1f;
        private float trocarSentidoEm;
        private float profundidadeDesejada;
        private float imersaoAtual;
        private float inclinacaoCurva;
        private float inclinacaoVertical;
        private float sacudida;
        private bool retomarAtaque;
        private bool criouConfiguracao;
        private TrailRenderer rastro;
        private FlutuacaoJangada flutuacaoJangada;
        private Vector3 posicaoJangadaAnterior;
        private bool temPosicaoJangadaAnterior;
        private float velocidadeJangadaAtual;

        private Transform corpo;
        private readonly List<MeshRenderer> partes = new List<MeshRenderer>();
        private readonly List<Color> coresOriginais = new List<Color>();
        private MaterialPropertyBlock blocoPiscar;
        private static readonly int IdCor = Shader.PropertyToID("_BaseColor");
        private static readonly int IdFase = Shader.PropertyToID("_OndulacaoFase");
        private static readonly int IdIntensidade = Shader.PropertyToID("_OndulacaoIntensidade");
        private static readonly Vector2[] Lados = { Vector2.up, Vector2.right, Vector2.down, Vector2.left };

        /// <summary>true enquanto está mordendo a jangada (a HUD mostra o alerta).</summary>
        public bool MordendoJangada => estado == Estado.Atacando;

        // Literais evitam Enum.ToString e sua alocação nas sequências do fotógrafo.
        public string EstadoAtual
        {
            get
            {
                switch (estado)
                {
                    case Estado.PreparandoAtaque: return "PreparandoAtaque";
                    case Estado.IndoAtacar: return "IndoAtacar";
                    case Estado.Atacando: return "Atacando";
                    case Estado.Recuando: return "Recuando";
                    case Estado.Fugindo: return "Fugindo";
                    case Estado.Cacando: return "Cacando";
                    case Estado.Morto: return "Morto";
                    default: return "Circulando";
                }
            }
        }

        public void ForcarAtaqueAgora()
        {
            if (estado != Estado.Morto && jangada != null && jangada.QuantidadeFundacoes > 1)
                EscolherAlvo();
        }

        private void Awake()
        {
            if (jangada != null) flutuacaoJangada = jangada.GetComponent<FlutuacaoJangada>();
            if (nado == null)
            {
                nado = ScriptableObject.CreateInstance<ConfiguracaoNadoTubarao>();
                criouConfiguracao = true;
            }
            blocoPiscar = new MaterialPropertyBlock();
            MontarVisual();
            MontarRastro();
            PrepararVida();
            vital.Restaurar(Balanceamento.Atual.vidaTubarao);
        }

        private void OnEnable() => OrigemFlutuante.AntesDeRecentrar += AntesDeRecentrar;

        private void OnDisable()
        {
            OrigemFlutuante.AntesDeRecentrar -= AntesDeRecentrar;
            LimparRastro();
        }

        private void OnDestroy()
        {
            if (criouConfiguracao) Destroy(nado);
        }

        private void AntesDeRecentrar(Vector3 deslocamento)
        {
            // Destinos usam coordenadas da jangada; a fuga guarda só uma direção.
            // TrailRenderer guarda vértices no mundo: limpar impede uma faixa de 1 km.
            temPosicaoJangadaAnterior = false;
            LimparRastro();
        }

        private void Start()
        {
            angulo = Random.value * 360f;
            transform.position = PontoDoCirculo();
            Vector3 posicao = transform.position;
            imersaoAtual = profundidade;
            profundidadeDesejada = profundidade;
            posicao.y = AlturaAgua(posicao) - profundidade;
            transform.position = posicao;
            trocarSentidoEm = ProximoIntervaloTrocaSentido();

            // Se o save diz que o tubarão estava morto, ele continua morto até a hora de voltar.
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado.tubaraoRenasceEm >= 0f)
            {
                estado = Estado.Morto;
                vital.Restaurar(0f);
                corpo.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || jangada == null) return;

            SelecionarJogador();
            EstadoJogo e = partida.Estado;
            Balanceamento b = Balanceamento.Atual;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            velocidadeJangadaAtual = LerVelocidadeJangada(dt);

            if (estado == Estado.Morto)
            {
                if (e.tempoDeJogo >= e.tubaraoRenasceEm) Renascer();
                return;
            }

            Vector3 inicio = transform.position;
            float yawAnterior = transform.eulerAngles.y;
            profundidadeDesejada = profundidade;
            tempoNado += dt;
            sacudida = Mathf.Max(0f, sacudida - dt);

            if (estado != Estado.Fugindo && estado != Estado.Recuando && estado != Estado.Cacando && JogadorNadandoPerto(18f))
            {
                estado = Estado.Cacando;
                relogioMordida = 1f;
            }

            switch (estado)
            {
                case Estado.Circulando:
                    Patrulhar(dt);
                    if (e.tempoDeJogo >= e.proximoAtaqueTubarao && jangada.QuantidadeFundacoes > 1) EscolherAlvo();
                    break;

                case Estado.PreparandoAtaque:
                    if (!AlvoAindaValido()) { Voltar(); break; }
                    relogio -= dt;
                    if (relogio <= 0f) { DesistirAtaque(); break; }
                    Vector3 preparacao = PontoDeAtaque() + DirecaoExterna() * nado.distanciaPreparacao;
                    Vector3 paraPreparacao = preparacao - transform.position;
                    paraPreparacao.y = 0f;
                    float limiarOrientacao = 0.2f + velocidadeJangadaAtual * dt;
                    // Perto do ponto, acompanha a deriva sem virar para a correnteza a cada quadro.
                    if (MoverPara(preparacao, velocidade + velocidadeJangadaAtual, dt, -1f,
                            paraPreparacao.sqrMagnitude > limiarOrientacao * limiarOrientacao) < 0.2f
                        && Mathf.Abs(imersaoAtual - profundidade) < 0.2f)
                    {
                        // Termina de apontar antes de arrancar: investida reta, focinho à frente.
                        Vector3 paraBorda = -DirecaoExterna();
                        OlharPara(paraBorda, dt);
                        if (Vector3.Dot(transform.forward, paraBorda) > 0.98f)
                        {
                            estado = Estado.IndoAtacar;
                            relogio = Mathf.Max(1f, nado.tempoLimiteAproximacao);
                            rapidezInvestida = velocidade * 0.5f;
                        }
                    }
                    break;

                case Estado.IndoAtacar:
                    if (!AlvoAindaValido())
                    {
                        Voltar();
                        break;
                    }
                    relogio -= dt;
                    if (relogio <= 0f) { DesistirAtaque(); break; }
                    rapidezInvestida = Mathf.MoveTowards(rapidezInvestida, velocidadeAtaque, nado.aceleracaoInvestida * dt);
                    if (MoverPara(PontoDeAtaque(), rapidezInvestida + velocidadeJangadaAtual, dt, nado.margemInvestida) < 0.12f)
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
                    Vector3 pontoMordida = PontoDeAtaque();
                    pontoMordida.y = transform.position.y;
                    transform.position = pontoMordida;
                    OlharPara(-DirecaoExterna(), dt);
                    relogioMordida -= dt;
                    if (relogioMordida <= 0f)
                    {
                        relogioMordida = 2.5f;
                        sacudida = nado.duracaoSacudida;
                        Respingos.Em(NaSuperficie(jangada.PosicaoMundo(alvo) + DirecaoExterna() * jangada.TamanhoCelula * 0.5f), 1.5f);
                        if (RegistroJogadores.Local != null && RegistroJogadores.Local.IdPlataforma == "jangada") ControlesToque.Vibrar();
                        SistemaAudio.Tocar("tubarao_morde", transform.position);
                        jangada.DanificarFundacao(alvo, b.danoMordidaJangada);
                        if (!AlvoAindaValido()) Voltar();
                    }
                    break;

                case Estado.Recuando:
                    relogio -= dt;
                    profundidadeDesejada = nado.profundidadeMergulho;
                    MoverPara(transform.position + direcaoFuga * nado.distanciaPreparacao,
                        velocidadeAtaque * nado.multiplicadorFuga, dt);
                    if (relogio <= 0f)
                    {
                        if (retomarAtaque && AlvoAindaValido()) IniciarPreparacaoAtaque();
                        else IniciarPatrulha();
                    }
                    break;

                case Estado.Fugindo:
                    relogio -= dt;
                    if (relogio > b.tempoFugindo - nado.duracaoArrancadaFuga)
                    {
                        profundidadeDesejada = nado.profundidadeMergulho;
                        MoverPara(transform.position + direcaoFuga * nado.distanciaPreparacao,
                            velocidadeAtaque * nado.multiplicadorFuga, dt);
                        SincronizarAngulo();
                    }
                    else Patrulhar(dt);
                    if (relogio <= 0f)
                    {
                        IniciarPatrulha();
                        golpes = 0;
                        vital.Curar(b.vidaTubarao * 0.3f);
                    }
                    break;

                case Estado.Cacando:
                    if (!JogadorNadandoPerto(25f))
                    {
                        IniciarPatrulha();
                        break;
                    }
                    relogioMordida -= dt;
                    float distanciaParada = relogioMordida > 0f ? nado.distanciaParadaCaca : 0f;
                    float distancia = MoverPara(jogador.transform.position, velocidadeAtaque + 0.5f, dt,
                        nado.margemCaca, true, distanciaParada);
                    if (distancia < 1.6f && relogioMordida <= 0f
                        && (jogador.transform.position - transform.position).sqrMagnitude < 1.6f * 1.6f)
                    {
                        relogioMordida = 1.5f;
                        if (jogador.Local) partida.DanoNoJogador(b.danoMordidaJogador, Textos.T("aviso.mordida"));
                        else if (jogador.transform != null && jogador.transform.TryGetComponent(out IDanificavel vitima))
                            vitima.ReceberDano(new Dano(b.danoMordidaJogador, TipoDano.Mordida, Faccao.Fauna, "tubarao"));
                        SistemaAudio.Tocar("tubarao_morde", transform.position);
                        Respingos.Em(NaSuperficie(transform.position), 1.5f);
                        IniciarRecuo(transform.position - jogador.transform.position, false);
                    }
                    break;
            }

            float aguaAtual = AjustarProfundidade(dt);
            Vector3 deslocamento = transform.position - inicio;
            deslocamento.y = 0f;
            velocidadeAtual = deslocamento.magnitude / dt;
            float giro = Mathf.DeltaAngle(yawAnterior, transform.eulerAngles.y) / dt;
            inclinacaoCurva = Mathf.Lerp(inclinacaoCurva,
                Mathf.Clamp(-giro * nado.fatorCurva, -nado.inclinacaoCurva, nado.inclinacaoCurva),
                1f - Mathf.Exp(-nado.suavidadeCorpo * dt));
            AnimarNado(dt, aguaAtual);
        }

        private void SelecionarJogador()
        {
            jogador = null;
            float menor = float.PositiveInfinity;
            var todos = RegistroJogadores.Todos;
            // A caça mede a distância no plano, como o nado original.
            for (int i = 0; i < todos.Count; i++)
            {
                IJogadorAlvo alvoJogador = todos[i];
                if (!alvoJogador.Ativo || alvoJogador.Estado != EstadoJogadorAlvo.Vivo ||
                    !(alvoJogador is ICorpoJogador corpoJogador) || !corpoJogador.Nadando) continue;
                Vector3 diferenca = alvoJogador.Posicao - transform.position;
                diferenca.y = 0f;
                float distancia = diferenca.sqrMagnitude;
                if (distancia >= menor) continue;
                menor = distancia;
                jogador = corpoJogador;
            }
            // Fora da caça, mantém a origem dos golpes e a direção de fuga.
            if (jogador == null && RegistroJogadores.MaisPerto(transform.position, out IJogadorAlvo perto))
                jogador = perto as ICorpoJogador;
        }

        private void EscolherAlvo()
        {
            // Sorteio por reservatório: sem lista temporária e só lados com mar aberto.
            int quantidade = 0;
            foreach (CelulaJangada celula in jangada.Dados.celulas)
            {
                var posicao = new Vector2Int(celula.x, celula.z);
                Vector3 centro = jangada.PosicaoLocal(posicao);
                for (int i = 0; i < Lados.Length; i++)
                {
                    if (!GeometriaRotaTubarao.LadoExterno(jangada.Limites,
                        new Vector2(centro.x, centro.z), Lados[i], jangada.TamanhoCelula)) continue;
                    quantidade++;
                    if (Random.Range(0, quantidade) != 0) continue;
                    alvo = posicao;
                    ladoAtaque = Lados[i];
                }
            }
            if (quantidade > 0) IniciarPreparacaoAtaque();
        }

        private void IniciarPreparacaoAtaque()
        {
            estado = Estado.PreparandoAtaque;
            relogio = Mathf.Max(1f, nado.tempoLimiteAproximacao);
        }

        private void DesistirAtaque()
        {
            Agendar(0f);
            IniciarPatrulha();
        }

        /// <summary>
        /// A fundação mirada ainda existe e pode ser mordida? A última fundação nunca some
        /// (ver Jangada.DanificarFundacao), então com uma só o tubarão desiste e volta a circular.
        /// </summary>
        private bool AlvoAindaValido()
        {
            Vector3 centro = jangada.PosicaoLocal(alvo);
            return jangada.Ocupada(alvo) && jangada.QuantidadeFundacoes > 1
                && GeometriaRotaTubarao.LadoExterno(jangada.Limites,
                    new Vector2(centro.x, centro.z), ladoAtaque, jangada.TamanhoCelula);
        }

        private void Voltar()
        {
            IniciarRecuo(DirecaoExterna(), false);
            Agendar(0f);
        }

        private void IniciarRecuo(Vector3 direcao, bool voltarAoAlvo)
        {
            estado = Estado.Recuando;
            profundidadeDesejada = nado.profundidadeMergulho;
            relogio = nado.duracaoRecuo;
            retomarAtaque = voltarAoAlvo;
            DefinirDirecaoFuga(direcao);
        }

        private void DefinirDirecaoFuga(Vector3 direcao)
        {
            direcao.y = 0f;
            direcaoFuga = direcao.sqrMagnitude > 0.01f ? direcao.normalized : -transform.forward;
        }

        private void IniciarPatrulha()
        {
            estado = Estado.Circulando;
            SincronizarAngulo();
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

        public void Atingir() => ReceberDano(new Dano(Balanceamento.Atual.danoLanca,
            TipoDano.Perfuracao, Faccao.Jogador, "jogador", transform.position,
            jogador != null ? transform.position - jogador.transform.position : Vector3.zero));

        private void AoReceberDano(Dano dano)
        {
            if (estado == Estado.Morto) return;

            Partida partida = Partida.Instancia;
            Balanceamento b = Balanceamento.Atual;
            golpes++;
            partida.Eventos.AvisarTubaraoAtingido(dano);
            Respingos.Em(NaSuperficie(transform.position), 1.2f);
            piscar = 0.25f;

            if (!vital.Vivo)
            {
                Morrer();
                return;
            }

            Vector3 direcaoAfastar = estado == Estado.Cacando && jogador != null
                ? transform.position - jogador.transform.position
                : (jangada != null ? transform.position - jangada.CentroMundo : -transform.forward);

            if (golpes < b.golpesParaEspantar)
            {
                bool voltarAoAlvo = estado == Estado.Atacando || estado == Estado.IndoAtacar
                    || estado == Estado.PreparandoAtaque || (estado == Estado.Recuando && retomarAtaque);
                IniciarRecuo(direcaoAfastar, voltarAoAlvo);
                return;
            }

            estado = Estado.Fugindo;
            relogio = b.tempoFugindo;
            DefinirDirecaoFuga(direcaoAfastar);
            partida.Estado.ataquesRepelidos++;
            Agendar(b.tempoFugindo);
            partida.Eventos.AvisarTubaraoEspantado();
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
                for (int i = 0; i < b.carnePorTubarao; i++)
                {
                    Vector3 posicao = transform.position + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                    posicao.y = 0f;
                    ItemFlutuante.Criar(carne, posicao);
                }
            }

            estado = Estado.Morto;
            LimparRastro();
            partida.Estado.tubaraoRenasceEm = partida.Estado.tempoDeJogo + b.tempoRenascerTubarao; // vai pro save
            corpo.gameObject.SetActive(false);
            partida.Estado.ataquesRepelidos++;
            Agendar(b.tempoRenascerTubarao);
            partida.Eventos.AvisarTubaraoMorto();
            partida.Avisar(Textos.T("aviso.tubarao_morto"));
        }

        private void Renascer()
        {
            PrepararVida();
            vital.Restaurar(Balanceamento.Atual.vidaTubarao);
            golpes = 0;
            piscar = 0f;
            inclinacaoCurva = 0f;
            inclinacaoVertical = 0f;
            velocidadeAtual = 0f;
            retomarAtaque = false;
            sacudida = 0f;
            relogio = 0f;
            relogioMordida = 0f;
            profundidadeDesejada = profundidade;
            imersaoAtual = profundidade;

            angulo = Random.value * 360f;
            Vector3 longe = jangada.CentroMundo + Quaternion.Euler(0f, angulo, 0f) * Vector3.forward * 45f;
            longe.y = AlturaAgua(longe) - profundidade;
            transform.position = longe;
            Vector3 paraJangada = jangada.CentroMundo - longe;
            paraJangada.y = 0f;
            if (paraJangada.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(paraJangada);

            corpo.localPosition = Vector3.zero;
            corpo.localRotation = Quaternion.identity;
            LimparRastro();
            AplicarPropriedadesShader(nado.intensidadeParado);
            corpo.gameObject.SetActive(true);
            IniciarPatrulha();
            Partida.Instancia.Estado.tubaraoRenasceEm = -1f;
        }

    }
}
