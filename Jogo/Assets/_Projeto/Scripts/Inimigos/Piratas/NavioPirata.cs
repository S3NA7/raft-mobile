using System;
using System.Collections;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.Progressao;
using Jogo.UI;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Navio pirata tier 1 (E9, GDD 11): máquina de estados dirigida por <see cref="LogicaNavioPirata"/>,
    /// movimento cinemático pelo <see cref="CorpoFlutuante"/> (roda na ordem 15 → CorpoFlutuante 20 →
    /// JogadorControle 50), 2 canhões com aviso de 2 s, 4 pontos fracos destrutíveis, rendição com bandeira
    /// branca, abordagem pela prancha ou escadas de corda, saque com loot/blueprint/mapa e afundamento.
    /// </summary>
    [DefaultExecutionOrder(15)] // antes do CorpoFlutuante (20) e do JogadorControle (50)
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CorpoFlutuante))]
    [RequireComponent(typeof(PlataformaNavio))]
    public sealed class NavioPirata : MonoBehaviour
    {
        private const float MeiaLarguraNavio = 2.5f;
        private const float ProfundidadeAfundamento = 8.5f;
        private const float DuracaoIcarBandeira = 1.6f;
        private const float CursoIcarBandeira = 3.8f;

        private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int IdBordaCor = Shader.PropertyToID("_BordaCor");
        private static readonly int IdBordaForca = Shader.PropertyToID("_BordaForca");

        [SerializeField] private CorpoFlutuante corpoFlutuante;
        [SerializeField] private PlataformaNavio plataforma;
        [Tooltip("Ordem canônica: [0..N-1] canhões, [N] mastro, [N+1] leme.")]
        [SerializeField] private PontoFracoNavio[] pontosFracos = new PontoFracoNavio[0];
        [SerializeField] private CanhaoPirata[] canhoes = new CanhaoPirata[0];
        [SerializeField] private ContainerSaqueNavio[] containers = new ContainerSaqueNavio[0];
        [Tooltip("Tier 2+ (E11): atiradores no convés. Com tripulação, o navio só se rende quando ela cai.")]
        [SerializeField] private AtiradorPirata[] atiradores = new AtiradorPirata[0];
        [SerializeField] private PranchaAbordagem prancha;
        [SerializeField] private GameObject bandeiraPirata;
        [SerializeField] private GameObject bandeiraBranca;
        [SerializeField] private Transform velaInteira;
        [SerializeField] private Transform velaRasgada;
        [Tooltip("Renderizadores da prancha e das escadas que ganham destaque sutil quando abordável.")]
        [SerializeField] private Renderer[] renderersAbordagem = new Renderer[0];
        [Tooltip("Marcadores emissivos sutis na prancha e nas escadas, ligados só no estado Abordavel.")]
        [SerializeField] private GameObject[] marcadoresAbordagem = new GameObject[0];

        private NavioPirataDefinicao definicao;
        private ConfigNavio config;
        private EstadoNavio estadoAtual = EstadoNavio.Avistado;
        private SituacaoNavio situacao;
        private Vector3 posicaoPlano;
        private float rumo;
        private float sentidoCirculo = 1f;
        private int ladoEncosto = 1; // +1 estibordo voltado à jangada, -1 bombordo
        private Vector3 deslocamentoAbordagem;
        private bool temDeslocamentoAbordagem;
        private bool desistindo;
        private bool deuXPRendicao;
        private bool deuXPSaque;
        private bool encerrado;
        private int sementeLoot = 1;
        private float relogioBolhas;
        private float faseVela;
        private Quaternion rotBaseVelaInteira = Quaternion.identity;
        private Quaternion rotBaseVelaRasgada = Quaternion.identity;
        private Quaternion rotBaseBandeiraPirata = Quaternion.identity;
        private Quaternion rotBaseBandeiraBranca = Quaternion.identity;
        private Vector3 posBaseBandeiraPirata;
        private Vector3 posBaseBandeiraBranca;
        private bool animandoBandeira;
        private float tempoIcarBandeira;
        private bool destaqueAbordagemAtivo;
        private float faseDestaqueAbordagem;
        private MaterialPropertyBlock blocoAbordagem;
        private EfeitoPoolPirata[] fumacasPontosFracos;
        private float[] vidasTemp;
        private readonly List<PilhaItem> lootTemp = new List<PilhaItem>(8);

        // FIX-02: ilhas por perto (posições do Unity, refeitas a cada quadro sem lixo) e o tamanho real do casco.
        private readonly ZonaIlha[] zonasIlha = new ZonaIlha[2];
        private int quantidadeZonas;
        private float raioCasco = 11f;
        private const float TempoInvertido = 14f;
        private float tempoInvertido;
        private float sentidoInvertido = 1f;

        /// <summary>Distância do centro do navio até a ponta mais longe do casco.</summary>
        public float RaioCasco => raioCasco;

        public EstadoNavio EstadoAtual => estadoAtual;
        public int Tier => definicao != null ? definicao.tier : 1;
        public bool PodeSaquear => !encerrado && !desistindo && (estadoAtual == EstadoNavio.Abordavel || estadoAtual == EstadoNavio.Rendido);
        public bool Encerrado => encerrado;
        public PlataformaNavio Plataforma => plataforma;

        /// <summary>Disparado quando o estado, um ponto fraco ou um saque muda (para atualizar o save).</summary>
        public event Action<NavioPirata> EstadoMudou;

        /// <summary>Disparado quando o navio afundou ou foi embora e deve ser removido.</summary>
        public event Action<NavioPirata> Encerrou;

        /// <summary>Usado pelo editor MontarNavio para ligar todas as referências do prefab.</summary>
        /// <summary>Editor (tier 2+): os atiradores do convés.</summary>
        public void ConfigurarTripulacao(AtiradorPirata[] novos) => atiradores = novos ?? new AtiradorPirata[0];

        /// <summary>Editor (M2-02): renderizadores e marcadores sutis de destaque na prancha e nas escadas.</summary>
        public void ConfigurarDestaquesAbordagem(Renderer[] renderers, GameObject[] marcadores)
        {
            renderersAbordagem = renderers ?? new Renderer[0];
            marcadoresAbordagem = marcadores ?? new GameObject[0];
        }

        public void ConfigurarPrefab(
            CorpoFlutuante novoCorpo,
            PlataformaNavio novaPlataforma,
            PontoFracoNavio[] novosPontos,
            CanhaoPirata[] novosCanhoes,
            ContainerSaqueNavio[] novosContainers,
            PranchaAbordagem novaPrancha,
            GameObject novaBandeiraPirata,
            GameObject novaBandeiraBranca,
            Transform novaVelaInteira,
            Transform novaVelaRasgada)
        {
            corpoFlutuante = novoCorpo;
            plataforma = novaPlataforma;
            pontosFracos = novosPontos ?? new PontoFracoNavio[0];
            canhoes = novosCanhoes ?? new CanhaoPirata[0];
            containers = novosContainers ?? new ContainerSaqueNavio[0];
            prancha = novaPrancha;
            bandeiraPirata = novaBandeiraPirata;
            bandeiraBranca = novaBandeiraBranca;
            velaInteira = novaVelaInteira;
            velaRasgada = novaVelaRasgada;
        }

        private void Awake()
        {
            if (corpoFlutuante == null) corpoFlutuante = GetComponent<CorpoFlutuante>();
            if (plataforma == null) plataforma = GetComponent<PlataformaNavio>();
            if (velaInteira != null) rotBaseVelaInteira = velaInteira.localRotation;
            if (velaRasgada != null) rotBaseVelaRasgada = velaRasgada.localRotation;
            if (bandeiraPirata != null)
            {
                rotBaseBandeiraPirata = bandeiraPirata.transform.localRotation;
                posBaseBandeiraPirata = bandeiraPirata.transform.localPosition;
            }
            if (bandeiraBranca != null)
            {
                rotBaseBandeiraBranca = bandeiraBranca.transform.localRotation;
                posBaseBandeiraBranca = bandeiraBranca.transform.localPosition;
            }
            blocoAbordagem = new MaterialPropertyBlock();
            raioCasco = MedirRaioCasco();
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;

        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            PararTodasFumacasDano();
            AplicarDestaqueAbordagem(false);
            for (int i = 0; i < canhoes.Length; i++)
                if (canhoes[i] != null) canhoes[i].CancelarAviso();
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            posicaoPlano += new Vector3(deslocamento.x, 0f, deslocamento.z);
        }

        // ---------- Inicialização e restauração de save ----------

        /// <summary>Cria um encontro novo no horizonte, vindo em direção à jangada.</summary>
        public void IniciarNovo(Vector3 posicaoInicial, float rumoInicial, NavioPirataDefinicao novaDefinicao)
        {
            PrepararBase(novaDefinicao);
            posicaoPlano = new Vector3(posicaoInicial.x, 0f, posicaoInicial.z);
            rumo = rumoInicial;
            sementeLoot = GerarSemente(posicaoInicial, Partida.Instancia);
            sentidoCirculo = UnityEngine.Random.value < 0.5f ? 1f : -1f;

            InicializarPontosFracos(null);
            InicializarAtiradores(null);
            for (int i = 0; i < containers.Length; i++)
                if (containers[i] != null) containers[i].Inicializar(this, false);

            estadoAtual = EstadoNavio.Avistado;
            situacao = new SituacaoNavio
            {
                tier = definicao.tier,
                pontos = ColetarPontosFracos(),
            };

            corpoFlutuante.Afundamento = 0f;
            corpoFlutuante.AdernarX = 0f;
            corpoFlutuante.AdernarZ = 0f;
            corpoFlutuante.Teleportar(posicaoPlano, rumo);

            AplicarBandeira(rendido: false, animar: false);
            AplicarDestaqueAbordagem(false);
            if (prancha != null) prancha.Recolher();

            SistemaAudio.Tocar("navio_sino", transform.position);
            Partida.Instancia?.Avisar(Textos.T("pirata.avistado"));
            EstadoMudou?.Invoke(this);
        }

        /// <summary>Restaura o navio a partir de <see cref="DadosNavio"/> (save v3).</summary>
        public void RestaurarDoSave(DadosNavio dados, NavioPirataDefinicao novaDefinicao, bool trazerJogadorParaConves, Vector3 localJogador)
        {
            PrepararBase(novaDefinicao);
            Vector3 posUnity = OrigemFlutuante.Origem.ParaUnity(dados.x, dados.z, 0f);
            posicaoPlano = new Vector3(posUnity.x, 0f, posUnity.z);
            rumo = dados.rumo;
            sementeLoot = GerarSemente(new Vector3((float)(dados.x % 10000d), 0f, (float)(dados.z % 10000d)), Partida.Instancia);
            sentidoCirculo = (Mathf.Abs(sementeLoot) & 1) == 0 ? 1f : -1f;

            InicializarPontosFracos(dados.vidaPontosFracos);
            InicializarAtiradores(dados.atiradoresVivos);

            bool todosSaqueados = containers.Length > 0;
            for (int i = 0; i < containers.Length; i++)
            {
                if (containers[i] == null) continue;
                bool ja = LogicaPontosFracosNavio.ContainerJaSaqueado(dados.bausSaqueados, containers[i].IdContainer);
                containers[i].Inicializar(this, ja);
                if (!ja) todosSaqueados = false;
            }

            estadoAtual = LogicaPontosFracosNavio.ParsearEstado(dados.estado, EstadoNavio.Aproximando);
            if (estadoAtual == EstadoNavio.Removido)
            {
                Encerrar();
                return;
            }

            situacao = new SituacaoNavio
            {
                tier = definicao.tier,
                pontos = ColetarPontosFracos(),
                saqueado = todosSaqueados,
                encostado = estadoAtual == EstadoNavio.Abordavel,
            };

            // Reconstroi o temporizador a partir da contagem regressiva salva (save v3).
            if (dados.tempoRestante >= 0d)
            {
                float restante = (float)dados.tempoRestante;
                if (estadoAtual == EstadoNavio.Rendido || estadoAtual == EstadoNavio.Abordavel)
                    situacao.tempoDesdeRendicao = Mathf.Clamp(config.tempoRendidoMaximo - restante, 0f, config.tempoRendidoMaximo);
                else if (estadoAtual == EstadoNavio.Afundando)
                    situacao.tempoNoEstado = Mathf.Clamp(config.tempoAfundando - restante, 0f, config.tempoAfundando);
                else
                    situacao.tempoSemAtencao = Mathf.Clamp(config.tempoIgnorado - restante, 0f, config.tempoIgnorado);
            }

            bool jaRendido = estadoAtual == EstadoNavio.Rendido || estadoAtual == EstadoNavio.Abordavel || estadoAtual == EstadoNavio.Afundando;
            deuXPRendicao = jaRendido;
            deuXPSaque = todosSaqueados;

            corpoFlutuante.Afundamento = estadoAtual == EstadoNavio.Afundando
                ? ProfundidadeAfundamento * Mathf.Clamp01(situacao.tempoNoEstado / Mathf.Max(1f, config.tempoAfundando))
                : 0f;
            corpoFlutuante.AdernarX = 0f;
            corpoFlutuante.AdernarZ = 0f;
            corpoFlutuante.Teleportar(posicaoPlano, rumo);

            AplicarBandeira(jaRendido, animar: false);
            if (estadoAtual != EstadoNavio.Afundando)
                SincronizarFumacasPontosFracos();
            if (estadoAtual == EstadoNavio.Abordavel)
            {
                ConfigurarAbordagemComJangada();
                AplicarDestaqueAbordagem(true);
            }
            else
            {
                AplicarDestaqueAbordagem(false);
                if (prancha != null) prancha.Recolher();
            }

            if (trazerJogadorParaConves && estadoAtual != EstadoNavio.Afundando)
                StartCoroutine(TrazerJogadorParaConvesDepois(localJogador));

            EstadoMudou?.Invoke(this);
        }

        private IEnumerator TrazerJogadorParaConvesDepois(Vector3 localSalvo)
        {
            // Partida.Start() faz um yield return null antes de teleportar o jogador para a jangada e
            // religar JogadorControle: esperamos até o jogador estar ativo para trazê-lo ao convés.
            yield return null;
            int tentativas = 0;
            while (tentativas < 10)
            {
                Partida partida = Partida.Instancia;
                IJogadorAlvo alvo = RegistroJogadores.Local;
                IJogadorLocal jogadorLocal = alvo as IJogadorLocal;
                if (partida != null && alvo != null && alvo.Ativo && jogadorLocal != null)
                {
                    Vector3 destino = plataforma.PisoEm(localSalvo, out _)
                        ? localSalvo
                        : new Vector3(0f, 1.65f, 0f);
                    jogadorLocal.EntrarNaPlataforma(plataforma, destino);
                    yield break;
                }
                tentativas++;
                yield return null;
            }
        }

        /// <summary>Grava o estado atual em <see cref="DadosNavio"/> (sem alocar listas novas).</summary>
        public void PreencherSave(DadosNavio destino)
        {
            if (destino == null) return;
            destino.tier = Tier;
            destino.estado = NomeEstado(desistindo ? EstadoNavio.Removido : estadoAtual);
            OrigemFlutuante.Origem.ParaAbsoluta(posicaoPlano, out destino.x, out destino.z);
            destino.rumo = rumo;

            if (destino.vidaPontosFracos == null) destino.vidaPontosFracos = new List<float>(pontosFracos.Length);
            destino.vidaPontosFracos.Clear();
            for (int i = 0; i < pontosFracos.Length; i++)
                destino.vidaPontosFracos.Add(pontosFracos[i] != null ? pontosFracos[i].VidaAtual : 0f);

            if (destino.atiradoresVivos == null) destino.atiradoresVivos = new List<bool>(atiradores.Length);
            destino.atiradoresVivos.Clear();
            for (int i = 0; i < atiradores.Length; i++)
                destino.atiradoresVivos.Add(atiradores[i] != null && atiradores[i].Vivo);

            if (destino.bausSaqueados == null) destino.bausSaqueados = new List<string>(containers.Length);
            destino.bausSaqueados.Clear();
            for (int i = 0; i < containers.Length; i++)
                if (containers[i] != null && containers[i].Saqueado)
                    destino.bausSaqueados.Add(containers[i].IdContainer);

            if (estadoAtual == EstadoNavio.Rendido || estadoAtual == EstadoNavio.Abordavel)
                destino.tempoRestante = Mathf.Max(0f, config.tempoRendidoMaximo - situacao.tempoDesdeRendicao);
            else if (estadoAtual == EstadoNavio.Afundando)
                destino.tempoRestante = Mathf.Max(0f, config.tempoAfundando - situacao.tempoNoEstado);
            else
                destino.tempoRestante = Mathf.Max(0f, config.tempoIgnorado - situacao.tempoSemAtencao);
        }

        /// <summary>Menu de depuração ("Render navio"): zera os pontos fracos do navio.</summary>
        public void ForcarRendicao()
        {
            if (encerrado || desistindo) return;
            for (int i = 0; i < pontosFracos.Length; i++)
            {
                if (pontosFracos[i] != null && pontosFracos[i].Vivo)
                    pontosFracos[i].ForcarDestruir();
            }
            for (int i = 0; i < atiradores.Length; i++)
                if (atiradores[i] != null && atiradores[i].Vivo) atiradores[i].Matar();
        }

        // ---------- Loop principal (zero lixo por quadro) ----------

        private void Update()
        {
            if (encerrado) return;
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null) return;

            float dt = Time.deltaTime;
            Jangada jangada = partida.Jangada;
            RegistroJogadores.MaisPerto(transform.position, out IJogadorAlvo alvoJogador);
            Transform jogador = alvoJogador is ICorpoJogador corpoJogador ? corpoJogador.transform : null;
            Vector3 centroJangada = jangada.CentroMundo;

            quantidadeZonas = SistemaIlhas.ZonasNavegacao(zonasIlha);
            AnimarVelasEBandeiras(dt);

            if (desistindo)
            {
                AtualizarFuga(dt, centroJangada);
                return;
            }

            // Atualiza situação atual para a máquina de estados pura.
            Vector3 delta = centroJangada - posicaoPlano;
            delta.y = 0f;
            float distancia = delta.magnitude;

            situacao.distanciaJangada = distancia;
            situacao.tempoNoEstado += dt;
            if (estadoAtual == EstadoNavio.Rendido || estadoAtual == EstadoNavio.Abordavel)
                situacao.tempoDesdeRendicao += dt;

            // Combate próximo mantém a atenção (o jogador não está ignorando se está lutando perto).
            if (estadoAtual == EstadoNavio.Aproximando || estadoAtual == EstadoNavio.Combate)
            {
                bool jogadorPerto = distancia <= config.distanciaCombate * 1.45f;
                situacao.tempoSemAtencao = jogadorPerto ? situacao.tempoSemAtencao + dt * 0.25f : situacao.tempoSemAtencao + dt;
            }

            situacao.pontos = ColetarPontosFracos();

            EstadoNavio proximo = LogicaNavioPirata.Proximo(estadoAtual, in situacao, in config);
            if (proximo != estadoAtual)
                TrocarEstado(proximo, distancia);

            if (encerrado || desistindo) return;

            AtualizarMovimento(dt, jangada, centroJangada);
            AtualizarCanhoes(dt, jangada, jogador);
            if (destaqueAbordagemAtivo) AtualizarPulsoAbordagem(dt);
        }

        private void TrocarEstado(EstadoNavio novo, float distanciaAtual)
        {
            EstadoNavio anterior = estadoAtual;

            // Se desistiu ainda visível perto da jangada, navega embora até sumir na neblina.
            if (novo == EstadoNavio.Removido && anterior != EstadoNavio.Afundando && distanciaAtual < config.distanciaDesistencia)
            {
                desistindo = true;
                PararTodasFumacasDano();
                AplicarDestaqueAbordagem(false);
                for (int i = 0; i < canhoes.Length; i++)
                    if (canhoes[i] != null) canhoes[i].CancelarAviso();
                Partida.Instancia?.Avisar(Textos.T("pirata.desistiu"));
                EstadoMudou?.Invoke(this);
                return;
            }

            estadoAtual = novo;
            situacao.tempoNoEstado = 0f;

            switch (novo)
            {
                case EstadoNavio.Rendido:
                    AplicarBandeira(rendido: true, animar: true);
                    SincronizarFumacasPontosFracos();
                    for (int i = 0; i < canhoes.Length; i++)
                        if (canhoes[i] != null) canhoes[i].CancelarAviso();
                    SistemaAudio.Tocar("navio_rendido", transform.position);
                    Partida.Instancia?.Avisar(Textos.T("pirata.rendido"));
                    if (!deuXPRendicao)
                    {
                        deuXPRendicao = true;
                        SistemaProgressao.Instancia?.GanharXPPadrao(definicao.fonteXPRendicao);
                    }
                    break;

                case EstadoNavio.Abordavel:
                    ConfigurarAbordagemComJangada();
                    AplicarDestaqueAbordagem(true);
                    Partida.Instancia?.Avisar(Textos.T("pirata.abordavel"));
                    break;

                case EstadoNavio.Afundando:
                    PararTodasFumacasDano();
                    AplicarDestaqueAbordagem(false);
                    if (prancha != null) prancha.Recolher();
                    // O convés deixa de ser piso: quem estiver em cima cai na água e nada (revisão do Antigravity).
                    if (plataforma != null) plataforma.enabled = false;
                    relogioBolhas = 0f;
                    SistemaAudio.Tocar("navio_afunda", transform.position);
                    Partida.Instancia?.Avisar(Textos.T("pirata.afundando"));
                    break;

                case EstadoNavio.Removido:
                    Encerrar();
                    return;
            }

            EstadoMudou?.Invoke(this);
        }

        private void AtualizarMovimento(float dt, Jangada jangada, Vector3 centroJangada)
        {
            float multVel = LogicaNavioPirata.MultiplicadorVelocidade(in situacao.pontos);
            bool soCirculo = LogicaNavioPirata.SoAndaEmCirculo(in situacao.pontos);

            switch (estadoAtual)
            {
                case EstadoNavio.Avistado:
                {
                    float rumoAlvo = RumoPara(Contornar(centroJangada - posicaoPlano, centroJangada));
                    rumo = Mathf.MoveTowardsAngle(rumo, rumoAlvo, definicao.velocidadeGiro * 0.5f * dt);
                    AvancarParaFrente(definicao.velocidadeAproximacao * 0.35f * multVel * dt);
                    break;
                }

                case EstadoNavio.Aproximando:
                {
                    if (soCirculo)
                    {
                        rumo += definicao.velocidadeGiroLemeQuebrado * sentidoCirculo * dt;
                    }
                    else
                    {
                        float rumoAlvo = RumoPara(Contornar(centroJangada - posicaoPlano, centroJangada));
                        rumo = Mathf.MoveTowardsAngle(rumo, rumoAlvo, definicao.velocidadeGiro * dt);
                    }
                    AvancarParaFrente(definicao.velocidadeAproximacao * multVel * dt);
                    break;
                }

                case EstadoNavio.Combate:
                {
                    if (soCirculo)
                    {
                        rumo += definicao.velocidadeGiroLemeQuebrado * sentidoCirculo * dt;
                    }
                    else
                    {
                        // Escolhe o sentido do círculo para mostrar um canhão ainda vivo à jangada.
                        float sentido = tempoInvertido > 0f ? sentidoInvertido : EscolherSentidoCombate();
                        tempoInvertido -= dt;
                        Vector3 deJangada = posicaoPlano - centroJangada;
                        deJangada.y = 0f;
                        float dist = deJangada.magnitude;
                        Vector3 radial = dist > 0.1f ? deJangada / dist : Vector3.forward;
                        Vector3 tangente = new Vector3(-radial.z * sentido, 0f, radial.x * sentido);
                        // Corrige distância suavemente para manter o raio de combate (~38 m).
                        float erroRaio = Mathf.Clamp((dist - config.distanciaCombate) / 14f, -0.75f, 0.75f);
                        Vector3 direcao = (tangente - radial * erroRaio).normalized;
                        Vector3 contornada = Contornar(direcao, centroJangada);
                        // A ilha fecha a volta completa: vai e volta pelo lado do mar, atirando, em vez de se espremer.
                        if (tempoInvertido <= 0f && Vector3.Dot(contornada, direcao) < 0.7f)
                        {
                            sentidoInvertido = -sentido;
                            tempoInvertido = TempoInvertido;
                        }
                        float rumoAlvo = RumoPara(contornada);
                        rumo = Mathf.MoveTowardsAngle(rumo, rumoAlvo, definicao.velocidadeGiro * dt);
                    }
                    AvancarParaFrente(definicao.velocidadeCombate * multVel * dt);
                    break;
                }

                case EstadoNavio.Rendido:
                {
                    AtualizarAproximacaoRendida(dt, jangada, centroJangada);
                    break;
                }

                case EstadoNavio.Abordavel:
                {
                    // Acompanha suavemente a deriva da jangada para a prancha continuar encaixada.
                    if (!temDeslocamentoAbordagem)
                    {
                        deslocamentoAbordagem = posicaoPlano - new Vector3(centroJangada.x, 0f, centroJangada.z);
                        temDeslocamentoAbordagem = true;
                    }
                    Vector3 alvoPlano = new Vector3(centroJangada.x, 0f, centroJangada.z) + deslocamentoAbordagem;
                    posicaoPlano = Vector3.MoveTowards(posicaoPlano, alvoPlano, 3f * dt);
                    break;
                }

                case EstadoNavio.Afundando:
                {
                    float frac = Mathf.Clamp01(situacao.tempoNoEstado / Mathf.Max(1f, config.tempoAfundando));
                    float curva = frac * frac;
                    corpoFlutuante.Afundamento = ProfundidadeAfundamento * curva;
                    corpoFlutuante.AdernarZ = 26f * frac * sentidoCirculo;
                    corpoFlutuante.AdernarX = 11f * frac;

                    relogioBolhas -= dt;
                    if (relogioBolhas <= 0f)
                    {
                        relogioBolhas = 0.45f;
                        Vector3 pontoBolha = transform.position + new Vector3(
                            UnityEngine.Random.Range(-2.2f, 2.2f), 0f, UnityEngine.Random.Range(-4.5f, 4.5f));
                        Ondas ondas = Ondas.Instancia;
                        pontoBolha.y = ondas != null ? ondas.AlturaEm(pontoBolha) : 0f;
                        PoolPiratas.EmitirBolha(pontoBolha);
                        Respingos.Em(pontoBolha, 1.1f);
                    }
                    break;
                }
            }

            PrenderForaDasIlhas();
            corpoFlutuante.Mover(posicaoPlano, rumo);
        }

        private void AtualizarAproximacaoRendida(float dt, Jangada jangada, Vector3 centroJangada)
        {
            float raioJangada = RaioJangada(jangada);
            float distanciaSegura = raioJangada + MeiaLarguraNavio + definicao.folgaEncostar;

            Vector3 deJangada = posicaoPlano - new Vector3(centroJangada.x, 0f, centroJangada.z);
            deJangada.y = 0f;
            Vector3 radial = deJangada.sqrMagnitude > 0.01f ? deJangada.normalized : Vector3.right;
            // Com a jangada perto de uma ilha, encosta pelo lado do mar.
            Vector2 lado = new Vector2(radial.x, radial.z);
            if (RotaIlha.LadoDoMar(new Vector2(centroJangada.x, centroJangada.z), zonasIlha, quantidadeZonas, ref lado))
                radial = new Vector3(lado.x, 0f, lado.y);
            Vector3 pontoEncosto = new Vector3(centroJangada.x, 0f, centroJangada.z) + radial * distanciaSegura;

            // Rumo paralelo à borda da jangada (encostado de lado, pronto para a prancha).
            Vector3 paralelo = new Vector3(-radial.z, 0f, radial.x);
            float rumoParalelo = RumoPara(paralelo);

            Vector3 ateEncosto = pontoEncosto - posicaoPlano;
            float distEncosto = ateEncosto.magnitude;

            if (distEncosto > 4.5f)
            {
                float rumoIr = RumoPara(ateEncosto);
                rumo = Mathf.MoveTowardsAngle(rumo, rumoIr, definicao.velocidadeGiro * 1.3f * dt);
                MoverContornando(pontoEncosto, definicao.velocidadeEncostar * dt);
            }
            else
            {
                rumo = Mathf.MoveTowardsAngle(rumo, rumoParalelo, definicao.velocidadeGiro * 1.6f * dt);
                MoverContornando(pontoEncosto, definicao.velocidadeEncostar * 0.7f * dt);
            }

            // Garante que o casco nunca atravessa a jangada.
            Vector3 atualRadial = posicaoPlano - new Vector3(centroJangada.x, 0f, centroJangada.z);
            atualRadial.y = 0f;
            float distMinima = raioJangada + MeiaLarguraNavio + 1.5f;
            if (atualRadial.magnitude < distMinima && atualRadial.sqrMagnitude > 1e-4f)
                posicaoPlano = new Vector3(centroJangada.x, 0f, centroJangada.z) + atualRadial.normalized * distMinima;

            float erroAngulo = Mathf.Abs(Mathf.DeltaAngle(rumo, rumoParalelo));
            if ((distEncosto <= 1.6f && erroAngulo <= 15f) || (situacao.tempoNoEstado >= 24f && distEncosto <= 6f))
                situacao.encostado = true;
        }

        private void ConfigurarAbordagemComJangada()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null) return;

            Jangada jangada = partida.Jangada;
            Vector3 centroJangada = jangada.CentroMundo;
            deslocamentoAbordagem = posicaoPlano - new Vector3(centroJangada.x, 0f, centroJangada.z);
            temDeslocamentoAbordagem = true;

            // Descobre qual lateral do navio (+X estibordo ou -X bombordo) está voltada para a jangada.
            Vector3 paraJangada = centroJangada - transform.position;
            paraJangada.y = 0f;
            ladoEncosto = Vector3.Dot(transform.right, paraJangada) >= 0f ? 1 : -1;

            if (prancha != null)
            {
                Vector3 bordaMaisProxima = PontoMaisProximoDaJangada(jangada, transform.position);
                prancha.Estender(ladoEncosto, bordaMaisProxima);
            }
        }

        private void AtualizarFuga(float dt, Vector3 centroJangada)
        {
            Vector3 afastar = posicaoPlano - new Vector3(centroJangada.x, 0f, centroJangada.z);
            afastar.y = 0f;
            if (afastar.sqrMagnitude < 1f) afastar = Vector3.forward;
            float rumoFuga = RumoPara(Contornar(afastar, posicaoPlano + afastar.normalized * 200f));
            rumo = Mathf.MoveTowardsAngle(rumo, rumoFuga, definicao.velocidadeGiro * dt);
            AvancarParaFrente(definicao.velocidadeFuga * dt);
            PrenderForaDasIlhas();
            corpoFlutuante.Mover(posicaoPlano, rumo);

            if (afastar.magnitude >= config.distanciaAvistar + 30f)
                Encerrar();
        }

        private void AtualizarCanhoes(float dt, Jangada jangada, Transform jogador)
        {
            bool podeAtirar = LogicaNavioPirata.Atira(estadoAtual);
            for (int i = 0; i < canhoes.Length; i++)
                if (canhoes[i] != null)
                    canhoes[i].AtualizarCombate(dt, podeAtirar, jangada, jogador);
            for (int i = 0; i < atiradores.Length; i++)
                if (atiradores[i] != null)
                    atiradores[i].AtualizarCombate(dt, podeAtirar, jogador);
        }

        private void AnimarVelasEBandeiras(float dt)
        {
            faseVela += dt;
            float balancoVela = Mathf.Sin(faseVela * 1.8f) * 3.5f;
            if (velaInteira != null && velaInteira.gameObject.activeSelf)
                velaInteira.localRotation = rotBaseVelaInteira * Quaternion.Euler(balancoVela, 0f, 0f);
            if (velaRasgada != null && velaRasgada.gameObject.activeSelf)
                velaRasgada.localRotation = rotBaseVelaRasgada * Quaternion.Euler(balancoVela * 1.4f, 0f, 0f);

            if (animandoBandeira) AnimarIcarBandeiraBranca(dt);

            float multBandeiraBranca = animandoBandeira ? 1.65f : 1f;
            float balancoBandeira = Mathf.Sin(faseVela * 4.2f) * 8f;
            if (bandeiraPirata != null && bandeiraPirata.activeSelf)
                bandeiraPirata.transform.localRotation = rotBaseBandeiraPirata * Quaternion.Euler(0f, balancoBandeira, 0f);
            if (bandeiraBranca != null && bandeiraBranca.activeSelf)
                bandeiraBranca.transform.localRotation = rotBaseBandeiraBranca * Quaternion.Euler(0f, balancoBandeira * multBandeiraBranca, 0f);
        }

        private void AnimarIcarBandeiraBranca(float dt)
        {
            tempoIcarBandeira += dt;
            float u = Mathf.Clamp01(tempoIcarBandeira / DuracaoIcarBandeira);

            // Bandeira pirata desce rápido no início enquanto a branca sobe até o topo do mastro.
            if (bandeiraPirata != null && bandeiraPirata.activeSelf)
            {
                float uDescer = Mathf.Clamp01(tempoIcarBandeira / (DuracaoIcarBandeira * 0.35f));
                bandeiraPirata.transform.localPosition = posBaseBandeiraPirata - Vector3.up * (uDescer * uDescer * 2.8f);
                if (uDescer >= 1f)
                {
                    bandeiraPirata.SetActive(false);
                    bandeiraPirata.transform.localPosition = posBaseBandeiraPirata;
                }
            }

            if (bandeiraBranca != null)
            {
                // Ease-out cúbico para chegada firme no topo do mastro + leve estalo de escala.
                float inv = 1f - u;
                float curva = 1f - inv * inv * inv;
                bandeiraBranca.transform.localPosition = posBaseBandeiraBranca - Vector3.up * (CursoIcarBandeira * (1f - curva));
                float escalaPop = 1f + Mathf.Sin(u * Mathf.PI) * 0.14f;
                bandeiraBranca.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, curva) * escalaPop;
            }

            if (u >= 1f)
            {
                animandoBandeira = false;
                if (bandeiraPirata != null)
                {
                    bandeiraPirata.SetActive(false);
                    bandeiraPirata.transform.localPosition = posBaseBandeiraPirata;
                }
                if (bandeiraBranca != null)
                {
                    bandeiraBranca.transform.localPosition = posBaseBandeiraBranca;
                    bandeiraBranca.transform.localScale = Vector3.one;
                }
            }
        }

        // ---------- Callbacks dos pontos fracos e do saque ----------

        private void AoFerirPontoFraco(PontoFracoNavio ponto, Dano dano)
        {
            // O jogador acertou o navio: zera o contador de "ignorado".
            situacao.tempoSemAtencao = 0f;
            EstadoMudou?.Invoke(this);
        }

        private void AoQuebrarPontoFraco(PontoFracoNavio ponto)
        {
            situacao.tempoSemAtencao = 0f;
            situacao.pontos = ColetarPontosFracos();
            if (!encerrado && !desistindo && estadoAtual != EstadoNavio.Afundando)
                LigarFumacaPontoFraco(ponto);
            EstadoMudou?.Invoke(this);
        }

        internal void AoSaquearContainer(ContainerSaqueNavio container, ICapacidadesInteracao capacidades)
        {
            Partida partida = Partida.Instancia;
            int nivel = SistemaProgressao.Instancia != null ? SistemaProgressao.Instancia.Nivel : 1;
            int sementeContainer = sementeLoot ^ (HashEstavel(container.IdContainer) * 73856093);

            string idBlueprint = definicao.idReceitaBlueprint;
            bool jaConhece = partida != null && !string.IsNullOrEmpty(idBlueprint) && partida.ConheceReceita(idBlueprint);
            IReadOnlyList<string> pistasAtuais = partida != null ? LogicaLootNavio.PistasRegistradas(partida.Estado) : null;

            EntradaLoot[] tabela = definicao.tabelaLoot != null && definicao.tabelaLoot.Length > 0
                ? definicao.tabelaLoot
                : LogicaLootNavio.CriarTabelaPadraoTier1();

            ResultadoSaqueNavio resultado = LogicaLootNavio.RolarContainer(
                tabela,
                nivel,
                sementeContainer,
                container.EhBauPrincipal,
                jaConhece,
                idBlueprint,
                definicao.chanceMapa,
                pistasAtuais,
                lootTemp);

            if (capacidades != null)
            {
                for (int i = 0; i < lootTemp.Count; i++)
                    capacidades.Dar(lootTemp[i].id, lootTemp[i].quantidade);
            }

            if (resultado.aprendeuBlueprint && partida != null)
            {
                partida.AprenderReceita(resultado.idReceitaBlueprint);
                partida.Avisar(Textos.F("savana.blueprint_aprendido", BancoItens.Nome(resultado.idReceitaBlueprint)));
            }

            if (!string.IsNullOrEmpty(resultado.idPistaMapa) && partida != null)
            {
                if (LogicaLootNavio.RegistrarPistaNoEstado(partida.Estado, resultado.idPistaMapa))
                    partida.Avisar(Textos.T("pirata.mapa_achado"));
            }

            bool todos = true;
            for (int i = 0; i < containers.Length; i++)
            {
                if (containers[i] != null && !containers[i].Saqueado)
                {
                    todos = false;
                    break;
                }
            }

            if (todos)
            {
                situacao.saqueado = true;
                if (!deuXPSaque)
                {
                    deuXPSaque = true;
                    SistemaProgressao.Instancia?.GanharXPPadrao(definicao.fonteXPSaque);
                    partida?.Avisar(Textos.T("pirata.saque_completo"));
                }
            }

            EstadoMudou?.Invoke(this);
        }

        // ---------- Auxiliares ----------

        private void PrepararBase(NavioPirataDefinicao novaDefinicao)
        {
            PararTodasFumacasDano();
            AplicarDestaqueAbordagem(false);
            definicao = novaDefinicao != null ? novaDefinicao : NavioPirataDefinicao.Tier1;
            config = definicao.ParaConfig();
            desistindo = false;
            if (plataforma != null) plataforma.enabled = true; // navio do pool voltando
            deuXPRendicao = false;
            deuXPSaque = false;
            encerrado = false;
            temDeslocamentoAbordagem = false;
            animandoBandeira = false;
            tempoIcarBandeira = 0f;
            if (fumacasPontosFracos == null || fumacasPontosFracos.Length != pontosFracos.Length)
                fumacasPontosFracos = new EfeitoPoolPirata[pontosFracos.Length];
            PoolPiratas.PreAquecer();
            if (prancha != null) prancha.Inicializar(this, plataforma);
        }

        /// <summary>Tier 2+: vivos (ou como no save), com atrasos diferentes para não atirarem juntos.</summary>
        private void InicializarAtiradores(IReadOnlyList<bool> vivosSalvos)
        {
            for (int i = 0; i < atiradores.Length; i++)
            {
                if (atiradores[i] == null) continue;
                bool vivo = vivosSalvos == null || i >= vivosSalvos.Count || vivosSalvos[i];
                atiradores[i].Iniciar(vivo, 1.2f + i * 1.9f);
            }
        }

        private void InicializarPontosFracos(IReadOnlyList<float> vidasSalvas)
        {
            int totalCanhoes = canhoes.Length;
            int slots = LogicaPontosFracosNavio.QuantidadeSlots(totalCanhoes);
            if (vidasTemp == null || vidasTemp.Length < slots) vidasTemp = new float[slots];

            LogicaPontosFracosNavio.RestaurarVidas(
                vidasSalvas,
                totalCanhoes,
                definicao.vidaCanhao,
                definicao.vidaMastro,
                definicao.vidaLeme,
                vidasTemp);

            for (int i = 0; i < pontosFracos.Length; i++)
            {
                PontoFracoNavio pf = pontosFracos[i];
                if (pf == null) continue;
                float vidaMax = LogicaPontosFracosNavio.VidaMaximaSlot(i, totalCanhoes, definicao.vidaCanhao, definicao.vidaMastro, definicao.vidaLeme);
                float vidaIni = i < vidasTemp.Length ? vidasTemp[i] : vidaMax;
                pf.Inicializar(vidaMax, vidaIni, AoFerirPontoFraco, AoQuebrarPontoFraco);
            }

            for (int i = 0; i < canhoes.Length; i++)
            {
                if (canhoes[i] != null)
                    canhoes[i].Inicializar(definicao, 1.5f + i * (definicao.intervaloTiro * 0.45f));
            }
        }

        private PontosFracosNavio ColetarPontosFracos()
        {
            int totalCanhoes = canhoes.Length;
            int canhoesVivos = 0;
            bool mastro = true;
            bool leme = true;

            for (int i = 0; i < pontosFracos.Length; i++)
            {
                PontoFracoNavio pf = pontosFracos[i];
                if (pf == null) continue;
                if (pf.Tipo == TipoPontoFraco.Canhao)
                {
                    if (pf.Vivo) canhoesVivos++;
                }
                else if (pf.Tipo == TipoPontoFraco.Mastro)
                {
                    mastro = pf.Vivo;
                }
                else if (pf.Tipo == TipoPontoFraco.Leme)
                {
                    leme = pf.Vivo;
                }
            }

            int atiradoresTotal = 0, atiradoresVivos = 0;
            for (int i = 0; i < atiradores.Length; i++)
            {
                if (atiradores[i] == null) continue;
                atiradoresTotal++;
                if (atiradores[i].Vivo) atiradoresVivos++;
            }

            return new PontosFracosNavio
            {
                atiradoresTotal = atiradoresTotal,
                atiradoresVivos = atiradoresVivos,
                canhoesTotal = totalCanhoes,
                canhoesVivos = canhoesVivos,
                mastroInteiro = mastro,
                lemeInteiro = leme,
            };
        }

        private float EscolherSentidoCombate()
        {
            // Se só bombordo (-1) estiver vivo, circula em sentido horário (-1) mostrando bombordo à jangada;
            // se só estibordo (+1) estiver vivo, circula em sentido anti-horário (+1) mostrando estibordo.
            bool temBombordo = false, temEstibordo = false;
            for (int i = 0; i < canhoes.Length; i++)
            {
                if (canhoes[i] == null || !canhoes[i].Vivo) continue;
                if (canhoes[i].Lado < 0) temBombordo = true;
                else temEstibordo = true;
            }
            if (temEstibordo && !temBombordo) return -1f;
            if (temBombordo && !temEstibordo) return 1f;
            return sentidoCirculo;
        }

        private void AplicarBandeira(bool rendido, bool animar)
        {
            animandoBandeira = false;
            tempoIcarBandeira = 0f;

            if (!rendido)
            {
                if (bandeiraPirata != null)
                {
                    bandeiraPirata.transform.localPosition = posBaseBandeiraPirata;
                    bandeiraPirata.SetActive(true);
                }
                if (bandeiraBranca != null)
                {
                    bandeiraBranca.transform.localPosition = posBaseBandeiraBranca;
                    bandeiraBranca.transform.localScale = Vector3.one;
                    bandeiraBranca.SetActive(false);
                }
                return;
            }

            if (animar && bandeiraBranca != null)
            {
                animandoBandeira = true;
                tempoIcarBandeira = 0f;
                if (bandeiraPirata != null)
                {
                    bandeiraPirata.transform.localPosition = posBaseBandeiraPirata;
                    bandeiraPirata.SetActive(true);
                }
                bandeiraBranca.transform.localPosition = posBaseBandeiraBranca - Vector3.up * CursoIcarBandeira;
                bandeiraBranca.transform.localScale = Vector3.one * 0.82f;
                bandeiraBranca.SetActive(true);
                return;
            }

            if (bandeiraPirata != null)
            {
                bandeiraPirata.transform.localPosition = posBaseBandeiraPirata;
                bandeiraPirata.SetActive(false);
            }
            if (bandeiraBranca != null)
            {
                bandeiraBranca.transform.localPosition = posBaseBandeiraBranca;
                bandeiraBranca.transform.localScale = Vector3.one;
                bandeiraBranca.SetActive(true);
            }
        }

        private void SincronizarFumacasPontosFracos()
        {
            if (pontosFracos == null || pontosFracos.Length == 0) return;
            if (fumacasPontosFracos == null || fumacasPontosFracos.Length != pontosFracos.Length)
                fumacasPontosFracos = new EfeitoPoolPirata[pontosFracos.Length];

            for (int i = 0; i < pontosFracos.Length; i++)
            {
                PontoFracoNavio pf = pontosFracos[i];
                if (pf != null && !pf.Vivo && fumacasPontosFracos[i] == null)
                    fumacasPontosFracos[i] = PoolPiratas.IniciarFumacaDano(pf.transform, OffsetFumacaPontoFraco(pf.Tipo));
            }
        }

        private void LigarFumacaPontoFraco(PontoFracoNavio ponto)
        {
            if (ponto == null || pontosFracos == null) return;
            if (fumacasPontosFracos == null || fumacasPontosFracos.Length != pontosFracos.Length)
                fumacasPontosFracos = new EfeitoPoolPirata[pontosFracos.Length];

            for (int i = 0; i < pontosFracos.Length; i++)
            {
                if (pontosFracos[i] == ponto)
                {
                    if (fumacasPontosFracos[i] == null)
                        fumacasPontosFracos[i] = PoolPiratas.IniciarFumacaDano(ponto.transform, OffsetFumacaPontoFraco(ponto.Tipo));
                    return;
                }
            }
        }

        private void PararTodasFumacasDano()
        {
            if (fumacasPontosFracos == null) return;
            for (int i = 0; i < fumacasPontosFracos.Length; i++)
            {
                if (fumacasPontosFracos[i] == null) continue;
                PoolPiratas.PararEfeito(fumacasPontosFracos[i]);
                fumacasPontosFracos[i] = null;
            }
        }

        private static Vector3 OffsetFumacaPontoFraco(TipoPontoFraco tipo)
        {
            switch (tipo)
            {
                case TipoPontoFraco.Mastro: return new Vector3(0f, 2.20f, 0f);
                case TipoPontoFraco.Leme: return new Vector3(0f, 1.15f, -0.20f);
                default: return new Vector3(0f, 0.55f, 0.20f);
            }
        }

        private void AplicarDestaqueAbordagem(bool ativo)
        {
            destaqueAbordagemAtivo = ativo;
            faseDestaqueAbordagem = 0f;

            if (marcadoresAbordagem != null)
            {
                for (int i = 0; i < marcadoresAbordagem.Length; i++)
                {
                    if (marcadoresAbordagem[i] != null && marcadoresAbordagem[i].activeSelf != ativo)
                        marcadoresAbordagem[i].SetActive(ativo);
                }
            }

            if (!ativo && renderersAbordagem != null)
            {
                for (int i = 0; i < renderersAbordagem.Length; i++)
                    if (renderersAbordagem[i] != null) renderersAbordagem[i].SetPropertyBlock(null);
            }
            else if (ativo)
            {
                AtualizarPulsoAbordagem(0f);
            }
        }

        private void AtualizarPulsoAbordagem(float dt)
        {
            faseDestaqueAbordagem += dt;
            if (renderersAbordagem == null || renderersAbordagem.Length == 0 || blocoAbordagem == null) return;

            float pulso = 0.5f + 0.5f * Mathf.Sin(faseDestaqueAbordagem * 2.8f);
            Color corTint = Color.Lerp(Color.white, new Color(1.16f, 1.10f, 0.92f, 1f), pulso * 0.65f);
            float forcaBorda = Mathf.Lerp(0.24f, 0.68f, pulso);

            blocoAbordagem.Clear();
            blocoAbordagem.SetColor(IdBaseColor, corTint);
            blocoAbordagem.SetColor(IdBordaCor, TemaUI.Latao);
            blocoAbordagem.SetFloat(IdBordaForca, forcaBorda);

            for (int i = 0; i < renderersAbordagem.Length; i++)
            {
                Renderer r = renderersAbordagem[i];
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                r.SetPropertyBlock(blocoAbordagem);
            }
        }

        // ---------- FIX-02: ilhas no caminho ----------

        /// <summary>Direção desejada já contornando as ilhas próximas (igual à desejada quando nenhuma está perto).</summary>
        private Vector3 Contornar(Vector3 desejada, Vector3 destino)
        {
            if (quantidadeZonas == 0) return desejada;
            Vector2 direcao = RotaIlha.Desviar(new Vector2(posicaoPlano.x, posicaoPlano.z), new Vector2(desejada.x, desejada.z),
                new Vector2(destino.x, destino.z), zonasIlha, quantidadeZonas, raioCasco);
            return new Vector3(direcao.x, 0f, direcao.y);
        }

        private void MoverContornando(Vector3 destino, float passo)
        {
            Vector3 ate = destino - posicaoPlano;
            ate.y = 0f;
            if (quantidadeZonas == 0 || ate.sqrMagnitude <= passo * passo)
                posicaoPlano = Vector3.MoveTowards(posicaoPlano, destino, passo);
            else
                posicaoPlano += Contornar(ate, destino) * passo;
        }

        /// <summary>Trava final: nenhuma ponta do casco chega à costa, aconteça o que acontecer antes.</summary>
        private void PrenderForaDasIlhas()
        {
            if (quantidadeZonas == 0) return;
            Vector2 presa = RotaIlha.Prender(new Vector2(posicaoPlano.x, posicaoPlano.z), zonasIlha, quantidadeZonas, raioCasco);
            posicaoPlano.x = presa.x;
            posicaoPlano.z = presa.y;
        }

        /// <summary>Mede o casco uma vez, pelas malhas do prefab (T1 e T2 têm tamanhos diferentes).</summary>
        private float MedirRaioCasco()
        {
            float maior = 0f;
            foreach (MeshRenderer desenho in GetComponentsInChildren<MeshRenderer>(true))
            {
                Bounds b = desenho.localBounds;
                Matrix4x4 paraNavio = transform.worldToLocalMatrix * desenho.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 canto = paraNavio.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
                    // Só perto da água: velas e mastros altos não encostam na praia.
                    if (canto.y < 3f) maior = Mathf.Max(maior, canto.x * canto.x + canto.z * canto.z);
                }
            }
            return maior > 1f ? Mathf.Sqrt(maior) * transform.lossyScale.x : 11f;
        }

        private void AvancarParaFrente(float passo)
        {
            float rad = rumo * Mathf.Deg2Rad;
            posicaoPlano.x += Mathf.Sin(rad) * passo;
            posicaoPlano.z += Mathf.Cos(rad) * passo;
        }

        private static float RumoPara(Vector3 direcao)
        {
            if (direcao.x * direcao.x + direcao.z * direcao.z < 1e-6f) return 0f;
            return Mathf.Atan2(direcao.x, direcao.z) * Mathf.Rad2Deg;
        }

        private static float RaioJangada(Jangada jangada)
        {
            Vector2 tamanho = jangada.Limites.size;
            return Mathf.Max(2f, tamanho.magnitude * 0.5f);
        }

        private static Vector3 PontoMaisProximoDaJangada(Jangada jangada, Vector3 referencia)
        {
            var celulas = jangada.Dados.celulas;
            if (celulas.Count == 0) return jangada.CentroMundo;
            Vector3 melhor = jangada.PosicaoMundo(new Vector2Int(celulas[0].x, celulas[0].z));
            float menorQuad = float.MaxValue;
            for (int i = 0; i < celulas.Count; i++)
            {
                Vector3 pos = jangada.PosicaoMundo(new Vector2Int(celulas[i].x, celulas[i].z));
                float dx = pos.x - referencia.x;
                float dz = pos.z - referencia.z;
                float q = dx * dx + dz * dz;
                if (q < menorQuad)
                {
                    menorQuad = q;
                    melhor = pos;
                }
            }
            return melhor;
        }

        private static int GerarSemente(Vector3 pos, Partida partida)
        {
            int t = partida != null && partida.Estado != null ? (int)(partida.Estado.tempoDeJogo * 10d) : 17;
            int h = Mathf.RoundToInt(pos.x * 13f) ^ (Mathf.RoundToInt(pos.z * 31f) << 7) ^ (t * 265443576);
            return h == 0 ? 12345 : h;
        }

        private static string NomeEstado(EstadoNavio estado)
        {
            switch (estado)
            {
                case EstadoNavio.Avistado: return "Avistado";
                case EstadoNavio.Aproximando: return "Aproximando";
                case EstadoNavio.Combate: return "Combate";
                case EstadoNavio.Rendido: return "Rendido";
                case EstadoNavio.Abordavel: return "Abordavel";
                case EstadoNavio.Afundando: return "Afundando";
                default: return "Removido";
            }
        }

        private static int HashEstavel(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return 0;
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < texto.Length; i++)
                {
                    hash ^= texto[i];
                    hash *= 16777619u;
                }
                return (int)hash;
            }
        }

        private void Encerrar()
        {
            if (encerrado) return;
            encerrado = true;
            PararTodasFumacasDano();
            AplicarDestaqueAbordagem(false);
            if (prancha != null) prancha.Recolher();
            for (int i = 0; i < canhoes.Length; i++)
                if (canhoes[i] != null) canhoes[i].CancelarAviso();
            gameObject.SetActive(false);
            Encerrou?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
