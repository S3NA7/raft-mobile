using System;
using Jogo.Combate;
using System.Collections;
using System.IO;
using Jogo.Construcao;
using Jogo.Inimigos;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Jogo.Core
{
    /// <summary>
    /// O "cérebro" da partida: guarda o estado do jogo, carrega e salva (JSON),
    /// e oferece as ações gerais (coletar, usar, fabricar, desmaiar, mensagens).
    /// </summary>
    [DefaultExecutionOrder(-200)] // precisa aplicar o save antes do Start da jangada
    public partial class Partida : MonoBehaviour
    {
        public static Partida Instancia { get; private set; }

        /// <summary>Para onde a correnteza leva a jangada.</summary>
        public static Vector3 DirecaoCorrente => new Vector3(1f, 0f, 0.5f).normalized;

        [SerializeField] private Jangada jangada;
        [SerializeField] private FlutuacaoJangada flutuacao;
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private Ilha ilha;
        [SerializeField] private Tubarao tubarao;
        [SerializeField] private Ondas ondas;

        [Tooltip("Segundos entre cada save automático.")]
        [SerializeField] private float intervaloSalvar = 30f;

        [Tooltip("Desligado em cenas de teste (ex.: cena de estresse): começa um jogo novo e nunca salva, " +
                 "para não estragar o save de verdade.")]
        [SerializeField] private bool usarSave = true;

        private const string ChaveEspaco = "Jogo.EspacoSave";

        private float relogioSalvar;
        private bool naoSalvarMais;
        private bool jogoNovo;
        private string avisoDoSave;
        private ArmazemSave armazem;

        public EstadoJogo Estado { get; private set; }
        public Inventario Inventario { get; } = new Inventario();
        public Jangada Jangada => jangada;
        public FlutuacaoJangada Flutuacao => flutuacao;
        public JogadorControle Jogador => jogador;
        public Tubarao Tubarao => tubarao;

        /// <summary>Avisos curtos para a HUD mostrar no topo da tela.</summary>
        public event Action<string> Mensagem;

        /// <summary>Um item entrou na mochila (id, quantidade). A HUD mostra na lista lateral.</summary>
        public event Action<string, int> Coletou;

        /// <summary>Eventos da partida (E1a): notificações para HUD, áudio e, depois, progressão. Limpos a cada partida.</summary>
        public EventosPartida Eventos { get; } = new EventosPartida();

        /// <summary>Onde ficam os saves (save1.json, save2.json, save3.json e as cópias).</summary>
        public static string PastaSave => Application.persistentDataPath;

        /// <summary>Espaço de save em uso (1 a 3). A tela inicial (C2-08) vai deixar escolher.</summary>
        public static int EspacoAtual
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ChaveEspaco, 1), 1, ArmazemSave.QuantidadeEspacos);
            set
            {
                PlayerPrefs.SetInt(ChaveEspaco, Mathf.Clamp(value, 1, ArmazemSave.QuantidadeEspacos));
                PlayerPrefs.Save();
            }
        }

        private void Awake()
        {
            Instancia = this;
            // A taxa de quadros (60 fps) é aplicada pelo Qualidade/TaxaDeQuadros ao abrir o jogo.
            if (Application.isMobilePlatform) Screen.sleepTimeout = SleepTimeout.NeverSleep;

            armazem = new ArmazemSave(PastaSave);
            EstadoJogo carregado = null;
            if (usarSave)
            {
                ResultadoCarregar resultado = armazem.Carregar(EspacoAtual);
                carregado = resultado.estado;
                if (!resultado.podeSalvar)
                {
                    naoSalvarMais = true; // não deu para tirar o arquivo estragado do caminho: não escreve por cima
                    Debug.LogWarning("Save com problema e não consegui guardá-lo à parte: esta sessão não vai salvar.");
                }
                avisoDoSave = AvisoDoCarregamento(resultado.situacao);
                if (resultado.situacao != SituacaoSave.Ok && resultado.situacao != SituacaoSave.Novo)
                {
                    Debug.LogWarning($"Save do espaço {EspacoAtual}: {resultado.situacao}");
                }
                // Uma linha para conferir pelo log (ferramentas\teste-celular.ps1 lê esta linha).
                Debug.Log($"[Save] espaço {EspacoAtual}: {resultado.situacao} · versão {(carregado != null ? carregado.versao : ArmazemSave.VersaoAtual)} · pode salvar: {(resultado.podeSalvar ? "sim" : "não")}");
            }
            else
            {
                naoSalvarMais = true; // cena de teste: nunca escreve no save
            }
            jogoNovo = carregado == null;
            Estado = carregado ?? new EstadoJogo();
            PrepararVidaJogador();
            RegrasAncora.CorrigirSaveAntigo(Estado);

            // A origem precisa existir antes da jangada, da ilha, do jogador e das ondas do save.
            OrigemFlutuante origem = GetComponent<OrigemFlutuante>();
            if (origem == null) origem = gameObject.AddComponent<OrigemFlutuante>();
            origem.Configurar(jangada.transform, Estado);
            OrigemFlutuante.Recentrou += AoRecentrar;

            VincularMochila(); // antes da jangada: um save antigo pode ganhar baús novos nela
            jangada.DefinirDados(Estado.jangada);
            _ = Baus; // cria o componente dos baús
            if (!jogoNovo) flutuacao.DefinirPosicao(Estado.posicaoJangada, Estado.rumoJangada);
            flutuacao.Deriva = DirecaoCorrente * Balanceamento.Atual.velocidadeDeriva;
            flutuacao.Ancorada = Estado.ancorada;

            ondas.DefinirTempo(Estado.tempoOndas);

            if (!Estado.ilhaPosicionada)
            {
                Estado.posicaoIlha = PosicaoIlhaAFrente();
                Estado.ilhaPosicionada = true;
            }
            if (Estado.proximoAtaqueTubarao < 0f) Estado.proximoAtaqueTubarao = Balanceamento.Atual.primeiroAtaque;
        }

        private bool carregamentoConcluido; // Salvar() só depois de o jogador estar no lugar (revisão do Antigravity)
        private bool salvarAoConcluirCarregamento;

        private IEnumerator Start()
        {
            ilha.Posicionar(Estado.posicaoIlha, Estado.coletadosNaIlha);

            // Espera um quadro: a jangada cria as peças e se ajusta à onda. Só então
            // o jogador é colocado em cima dela (senão ele atravessa o piso e cai na água).
            jogador.enabled = false;
            yield return null;
            Physics.SyncTransforms();

            // A HUD já está ouvindo as mensagens: avisa se o save precisou ser recuperado.
            if (avisoDoSave != null) Avisar(avisoDoSave);
            if (bausDaMigracao > 0) Avisar(Textos.T("aviso.mochila_em_baus"));

            if (jogoNovo)
            {
                // Começa no meio de uma fundação (e não na emenda entre elas).
                CelulaJangada primeira = jangada.Dados.celulas[0];
                Estado.posicaoJogadorLocal = jangada.PosicaoLocal(new Vector2Int(primeira.x, primeira.z));
            }

            // Estava no navio (E9)? Por segurança começa na jangada; o navio, ao voltar do save, leva o jogador
            // de novo para o convés (DiretorEncontros/NavioPirata chamam JogadorControle.EntrarNaPlataforma).
            bool estavaNoNavio = Estado.plataformaJogador == PlataformaNavio.Id && jangada.Dados.celulas.Count > 0;
            Vector3 localJangada = estavaNoNavio
                ? jangada.PosicaoLocal(new Vector2Int(jangada.Dados.celulas[0].x, jangada.Dados.celulas[0].z))
                : Estado.posicaoJogadorLocal;
            Vector3 posicao = Estado.jogadorNaJangada || estavaNoNavio
                ? jangada.transform.TransformPoint(localJangada) + jangada.transform.up * 0.15f
                : Estado.posicaoJogadorMundo + Vector3.up * 0.2f;
            jogador.Teleportar(posicao, Estado.olharJogador);
            jogador.enabled = true;
            yield return null; // o navio salvo (se houver) leva o jogador de volta ao convés neste meio-tempo
            yield return null;
            carregamentoConcluido = true;
            if (salvarAoConcluirCarregamento)
            {
                salvarAoConcluirCarregamento = false;
                Salvar();
            }
        }

        private void OnDestroy()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            Eventos.Limpar();
            if (Instancia == this)
            {
                PausaJogo.EncerrarPartida();
                Instancia = null;
            }
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            Estado.origemMundoX = OrigemFlutuante.Origem.x;
            Estado.origemMundoZ = OrigemFlutuante.Origem.z;
            Estado.posicaoIlha += deslocamento;
            Estado.posicaoJangada += deslocamento;
            Estado.posicaoJogadorMundo += deslocamento;
            // posicaoJogadorLocal, cama e alvos da grade continuam nas coordenadas da jangada.
        }

        private void Update()
        {
            if (PausaJogo.Pausado) return;
            Estado.tempoDeJogo += Time.deltaTime;
            relogioSalvar += Time.deltaTime;
            if (relogioSalvar >= intervaloSalvar || (salvarEm >= 0f && Time.time >= salvarEm)) Salvar();
        }

        private float salvarEm = -1f;

        /// <summary>
        /// Salva daqui a pouco (uma vez só, mesmo com vários pedidos). Construir várias peças seguidas gravaria o
        /// arquivo a cada uma, com uma travadinha. Sair do jogo ou ir para o segundo plano salva na hora.
        /// </summary>
        public void PedirSave(float atraso = 4f)
        {
            if (salvarEm < 0f) salvarEm = Time.time + Mathf.Max(0f, atraso);
        }

        private void OnApplicationPause(bool pausado)
        {
            if (!Application.isMobilePlatform) return; // não pausa as provas do editor ao trocar de janela
            if (PausaJogo.DefinirSuspensao(pausado)) AoEntrarEmSegundoPlano();
        }

        private void OnApplicationFocus(bool temFoco)
        {
            if (!Application.isMobilePlatform) return;
            if (PausaJogo.DefinirFoco(temFoco)) AoEntrarEmSegundoPlano();
        }

        private void AoEntrarEmSegundoPlano()
        {
            // A pausa já foi aplicada. Não escreve posições provisórias durante o carregamento
            // e não grava duas vezes quando o Android envia perda de foco seguida de suspensão.
            ControlesToque.CancelarGestos();
            Configuracoes.Gravar();
            if (carregamentoConcluido) Salvar();
            else salvarAoConcluirCarregamento = true;
        }

        private void OnApplicationQuit()
        {
            Configuracoes.Gravar();
            Salvar();
        }

        // ---------- Ações ----------

        public void Avisar(string texto) => Mensagem?.Invoke(texto);

        /// <summary>Direção do vento agora (muda devagar com o tempo). As velas aproveitam o vento a favor.</summary>
        public Vector3 Vento
        {
            get
            {
                float t = Estado != null ? (float)(Estado.tempoDeJogo % 100000d) : 0f;
                float baseAngulo = Mathf.Atan2(DirecaoCorrente.x, DirecaoCorrente.z) * Mathf.Rad2Deg;
                float angulo = baseAngulo + 70f * Mathf.Sin(t / 97f) + 30f * Mathf.Sin(t / 41f + 1.3f);
                return Quaternion.Euler(0f, angulo, 0f) * Vector3.forward;
            }
        }

        /// <summary>Para onde a jangada está indo (correnteza + velas). Parada, usa a correnteza.</summary>
        public Vector3 DirecaoMovimento
        {
            get
            {
                Vector3 velocidade = flutuacao != null ? flutuacao.VelocidadeAtual : Vector3.zero;
                velocidade.y = 0f;
                return velocidade.sqrMagnitude > 0.04f ? velocidade.normalized : DirecaoCorrente;
            }
        }

        public Vector3 PosicaoIlhaAFrente()
        {
            Balanceamento b = Balanceamento.Atual;
            Vector3 frente = DirecaoMovimento;
            Vector3 lado = new Vector3(-frente.z, 0f, frente.x);
            Vector3 posicao = jangada.transform.position + frente * b.distanciaIlha + lado * b.desvioLateralIlha;
            posicao.y = 0f;
            return posicao;
        }

        /// <summary>Guarda um item pego (barris são abertos na hora).</summary>
        public void Coletar(ItemDefinicao item, int quantidade)
        {
            if (item == null) return;
            Estado.itensColetados += quantidade;

            if (item.id == "barril")
            {
                // A rede de coleta pode entregar vários barris de uma vez: abre cada um.
                for (int i = 0; i < quantidade; i++) AbrirBarril();
                return;
            }
            Dar(item.id, quantidade);
        }

        /// <summary>Põe um item na mochila e avisa a HUD.</summary>
        public void Dar(string id, int quantidade)
        {
            if (string.IsNullOrEmpty(id) || quantidade <= 0) return;
            Inventario.Adicionar(id, quantidade);
            Coletou?.Invoke(id, quantidade);
        }

        private void AbrirBarril()
        {
            Dar("tabua", Random.Range(2, 4));
            Dar("plastico", Random.Range(1, 3));
            Dar("folha", Random.Range(1, 3));
            if (Random.value < 0.5f) Dar("batata", 1);
            if (Random.value < 0.25f) Dar("corda", 1);
        }

        /// <summary>Come ou bebe um item.</summary>
        public void UsarItem(string id)
        {
            ItemDefinicao item = BancoItens.Item(id);
            if (!UsoItem.Usar(item, Inventario, this)) return;

            if (item.Consumivel && !string.IsNullOrEmpty(item.sobraAoUsar)) Dar(item.sobraAoUsar, 1);
            if (item.fome <= 0f && item.sede <= 0f) return;
            Avisar(item.sede > 0f ? Textos.F("aviso.bebeu", BancoItens.Nome(id)) : Textos.F("aviso.comeu", BancoItens.Nome(id)));
            // P4-03: a mão leva a comida/bebida até a boca.
            if (animacaoMao == null) animacaoMao = FindAnyObjectByType<AnimacaoMao>();
            if (animacaoMao != null) animacaoMao.Consumir(item.sede > item.fome);
        }

        private AnimacaoMao animacaoMao;

        public void Fabricar(ReceitaDefinicao receita)
        {
            if (receita.precisaBlueprint && !ConheceReceita(receita.resultado))
            {
                Avisar(Textos.T("aviso.receita_bloqueada"));
                return;
            }
            if (!Inventario.TemIngredientes(receita))
            {
                Avisar(Textos.F("aviso.faltam_receita", BancoItens.Nome(receita.resultado)));
                return;
            }
            foreach (Ingrediente ingrediente in receita.ingredientes) Inventario.RemoverComBaus(ingrediente.id, ingrediente.quantidade);
            Dar(receita.resultado, receita.quantidade);
            Eventos.AvisarFabricou(receita.resultado);
        }

        public void Ancorar(bool ancorada)
        {
            if (ancorada && !jangada.TemAncora) return;
            flutuacao.Ancorada = ancorada;
            Estado.ancorada = ancorada;
            Avisar(ancorada ? Textos.T("aviso.ancora_baixada") : Textos.T("aviso.ancora_recolhida"));
        }

        /// <summary>Menu de depuração (só no APK de teste e no editor): não toma dano nem passa fome/sede.</summary>
        private bool invencivel;
        public bool Invencivel
        {
            get => invencivel;
            set { invencivel = value; if (VidaJogador != null) VidaJogador.Invencivel = value; }
        }

        public void DanoNoJogador(float dano, string aviso)
        {
            DanoNoJogador(new Dano(dano, TipoDano.Mordida, Faccao.Fauna, "tubarao"), aviso);
        }

        /// <summary>Vida zerou: acorda na jangada, sem perder as construções nem a mochila.</summary>
        public void Desmaiar()
        {
            PrepararVidaJogador();
            VidaJogador.Restaurar(Balanceamento.Atual.vidaAposDesmaio);
            Estado.fome = Mathf.Max(Estado.fome, 40f);
            Estado.sede = Mathf.Max(Estado.sede, 40f);

            // Renasce na cama, se ela ainda existir; senão na primeira fundação.
            Vector2Int lugar = jangada.QuantidadeFundacoes > 0
                ? new Vector2Int(jangada.Dados.celulas[0].x, jangada.Dados.celulas[0].z)
                : Vector2Int.zero;
            int andar = 0;
            DadosEstacao cama = Estado.temCama ? jangada.Dados.Estacao(Estado.camaX, Estado.camaAndar, Estado.camaZ) : null;
            if (cama != null && cama.tipo == "cama") { lugar = new Vector2Int(cama.x, cama.z); andar = cama.andar; }

            jogador.Teleportar(jangada.transform.TransformPoint(jangada.PosicaoLocal(lugar, andar)) + jangada.transform.up * 0.15f, jogador.Yaw);
            jogador.EncherOxigenio();
            Avisar(Textos.T("aviso.desmaiou"));
            Eventos.AvisarDesmaiou();
        }

        public void DefinirCama(Vector2Int celula, int andar = 0)
        {
            Estado.temCama = true;
            Estado.camaAndar = andar;
            Estado.camaX = celula.x;
            Estado.camaZ = celula.y;
        }

        /// <summary>Dormir na cama: só de noite; acorda de manhã com um pouco mais de fome e sede.</summary>
        public void Dormir()
        {
            if (!CicloDia.EhNoite(Estado.horaDoDia))
            {
                Avisar(Textos.T("aviso.dormir_noite"));
                return;
            }
            Estado.horaDoDia = 0.27f;
            Estado.fome = Mathf.Max(5f, Estado.fome - 10f);
            Estado.sede = Mathf.Max(5f, Estado.sede - 15f);
            Avisar(Textos.T("aviso.bom_dia"));
            Salvar();
        }

        // ---------- Save ----------

        /// <summary>Salva no espaço atual. Devolve true só se o arquivo foi gravado e conferido.</summary>
        public bool Salvar()
        {
            relogioSalvar = 0f;
            salvarEm = -1f;
            if (naoSalvarMais || Estado == null || !carregamentoConcluido) return false; // antes: o jogador ainda não foi posto

            Estado.posicaoJangada = jangada.transform.position;
            Estado.origemMundoX = OrigemFlutuante.Origem.x;
            Estado.origemMundoZ = OrigemFlutuante.Origem.z;
            if (ilha != null) Estado.posicaoIlha = ilha.transform.position;
            Estado.rumoJangada = jangada.transform.eulerAngles.y;
            Estado.ancorada = flutuacao.Ancorada;
            Estado.tempoOndas = ondas.Tempo;
            Estado.jogadorNaJangada = jogador.NaJangada;
            // Identidade da plataforma (E9): no navio, a posição local é a do convés.
            Estado.plataformaJogador = jogador.NaPlataforma ? jogador.Plataforma.IdPlataforma : "mundo";
            Estado.posicaoJogadorLocal = jogador.NaPlataforma && !jogador.NaJangada
                ? jogador.PosicaoLocalNaPlataforma
                : jangada.transform.InverseTransformPoint(jogador.transform.position);
            Estado.posicaoJogadorMundo = jogador.transform.position;
            Estado.olharJogador = jogador.Yaw;
            // O fôlego vive no JogadorControle, não no save v3: ao reabrir a cena ele começa cheio.
            // Voltar do segundo plano no mesmo processo mantém o fôlego parcial, com o tempo pausado.

            // Arquivo temporário, conferência, cópia do save anterior (.bak) e troca: ver ArmazemSave.
            string erro = armazem.Salvar(EspacoAtual, Estado);
            if (erro != null) Debug.LogWarning("Não consegui salvar o jogo: " + erro);
            Eventos.AvisarSalvou(erro == null);
            return erro == null;
        }

        /// <summary>Aviso curto do próprio mundo quando o save precisou de ajuda (ou null).</summary>
        private static string AvisoDoCarregamento(SituacaoSave situacao)
        {
            switch (situacao)
            {
                case SituacaoSave.RecuperadoDaCopia: return Textos.T("aviso.save_recuperado");
                case SituacaoSave.Corrompido: return Textos.T("aviso.save_corrompido");
                default: return null; // jogo novo, normal ou recuperado sem perda (.tmp)
            }
        }

        /// <summary>Apaga o save e recomeça do zero.</summary>
        public void NovoJogo()
        {
            PausaJogo.EncerrarPartida(); // a cena nova não pode nascer com o tempo parado
            naoSalvarMais = true;
            if (!usarSave)
            {
                // Cena de teste: só recomeça, sem tocar no save de verdade.
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            string erro = armazem.Apagar(EspacoAtual);
            if (erro != null) Debug.LogWarning("Não consegui apagar o save: " + erro);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
