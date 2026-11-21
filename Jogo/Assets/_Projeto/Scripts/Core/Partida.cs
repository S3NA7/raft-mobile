using System;
using System.Collections;
using System.IO;
using Jogo.Construcao;
using Jogo.Inimigos;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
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
    public class Partida : MonoBehaviour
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

        private float relogioSalvar;
        private bool naoSalvarMais;
        private bool jogoNovo;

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

        public static string CaminhoSave => Path.Combine(Application.persistentDataPath, "save.json");

        private void Awake()
        {
            Instancia = this;
            // A taxa de quadros (60 fps) é aplicada pelo Qualidade/TaxaDeQuadros ao abrir o jogo.
            if (Application.isMobilePlatform) Screen.sleepTimeout = SleepTimeout.NeverSleep;

            EstadoJogo carregado = null;
            if (usarSave)
            {
                carregado = Carregar(out bool falhouAoCarregar);
                if (falhouAoCarregar) GuardarSaveComProblema();
            }
            else
            {
                naoSalvarMais = true; // cena de teste: nunca escreve no save
            }
            jogoNovo = carregado == null;
            Estado = carregado ?? new EstadoJogo();

            jangada.DefinirDados(Estado.jangada);
            if (!jogoNovo) flutuacao.DefinirPosicao(Estado.posicaoJangada, Estado.rumoJangada);
            flutuacao.Deriva = DirecaoCorrente * Balanceamento.Atual.velocidadeDeriva;
            flutuacao.Ancorada = Estado.ancorada;

            Inventario.Carregar(Estado.inventario);
            ondas.DefinirTempo(Estado.tempoOndas);

            if (!Estado.ilhaPosicionada)
            {
                Estado.posicaoIlha = PosicaoIlhaAFrente();
                Estado.ilhaPosicionada = true;
            }
            if (Estado.proximoAtaqueTubarao < 0f) Estado.proximoAtaqueTubarao = Balanceamento.Atual.primeiroAtaque;
        }

        private IEnumerator Start()
        {
            ilha.Posicionar(Estado.posicaoIlha, Estado.coletadosNaIlha);

            // Espera um quadro: a jangada cria as peças e se ajusta à onda. Só então
            // o jogador é colocado em cima dela (senão ele atravessa o piso e cai na água).
            jogador.enabled = false;
            yield return null;
            Physics.SyncTransforms();

            if (jogoNovo)
            {
                // Começa no meio de uma fundação (e não na emenda entre elas).
                CelulaJangada primeira = jangada.Dados.celulas[0];
                Estado.posicaoJogadorLocal = jangada.PosicaoLocal(new Vector2Int(primeira.x, primeira.z));
            }

            Vector3 posicao = Estado.jogadorNaJangada
                ? jangada.transform.TransformPoint(Estado.posicaoJogadorLocal) + jangada.transform.up * 0.15f
                : Estado.posicaoJogadorMundo + Vector3.up * 0.2f;
            jogador.Teleportar(posicao, Estado.olharJogador);
            jogador.enabled = true;
        }

        private void OnDestroy()
        {
            if (Instancia == this) Instancia = null;
        }

        private void Update()
        {
            Estado.tempoDeJogo += Time.deltaTime;
            relogioSalvar += Time.deltaTime;
            if (relogioSalvar >= intervaloSalvar) Salvar();
        }

        private void OnApplicationPause(bool pausado)
        {
            if (pausado) Salvar();
        }

        private void OnApplicationQuit() => Salvar();

        // ---------- Ações ----------

        public void Avisar(string texto) => Mensagem?.Invoke(texto);

        /// <summary>Direção do vento agora (muda devagar com o tempo). As velas aproveitam o vento a favor.</summary>
        public Vector3 Vento
        {
            get
            {
                float t = Estado != null ? Estado.tempoDeJogo : 0f;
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
            if (item == null || !item.Consumivel || !Inventario.Remover(id)) return;

            Estado.fome = Mathf.Min(100f, Estado.fome + item.fome);
            Estado.sede = Mathf.Min(100f, Estado.sede + item.sede);
            if (!string.IsNullOrEmpty(item.sobraAoUsar)) Dar(item.sobraAoUsar, 1);
            Avisar(item.sede > 0f ? "Bebeu " + item.nome : "Comeu " + item.nome);
        }

        public void Fabricar(ReceitaDefinicao receita)
        {
            if (!Inventario.TemIngredientes(receita))
            {
                Avisar("Faltam materiais para " + BancoItens.Nome(receita.resultado) + ".");
                return;
            }
            foreach (Ingrediente ingrediente in receita.ingredientes) Inventario.Remover(ingrediente.id, ingrediente.quantidade);
            Dar(receita.resultado, receita.quantidade);
        }

        public void Ancorar(bool ancorada)
        {
            flutuacao.Ancorada = ancorada;
            Estado.ancorada = ancorada;
            Avisar(ancorada ? "Âncora baixada" : "Âncora recolhida");
        }

        public void DanoNoJogador(float dano, string aviso)
        {
            Estado.vida -= dano;
            Avisar(aviso);
            if (Estado.vida <= 0f) Desmaiar();
        }

        /// <summary>Vida zerou: acorda na jangada, sem perder as construções nem a mochila.</summary>
        public void Desmaiar()
        {
            Estado.vida = 60f;
            Estado.fome = Mathf.Max(Estado.fome, 40f);
            Estado.sede = Mathf.Max(Estado.sede, 40f);

            // Renasce na cama, se ela ainda existir; senão na primeira fundação.
            Vector2Int lugar = jangada.QuantidadeFundacoes > 0
                ? new Vector2Int(jangada.Dados.celulas[0].x, jangada.Dados.celulas[0].z)
                : Vector2Int.zero;
            DadosEstacao cama = Estado.temCama ? jangada.Dados.Estacao(Estado.camaX, Estado.camaZ) : null;
            if (cama != null && cama.tipo == "cama") lugar = new Vector2Int(cama.x, cama.z);

            jogador.Teleportar(jangada.PosicaoMundo(lugar) + jangada.transform.up * 0.15f, jogador.Yaw);
            Avisar("Você desmaiou e acordou na jangada");
        }

        public void DefinirCama(Vector2Int celula)
        {
            Estado.temCama = true;
            Estado.camaX = celula.x;
            Estado.camaZ = celula.y;
        }

        /// <summary>Dormir na cama: só de noite; acorda de manhã com um pouco mais de fome e sede.</summary>
        public void Dormir()
        {
            if (!CicloDia.EhNoite(Estado.horaDoDia))
            {
                Avisar("Só dá para dormir à noite");
                return;
            }
            Estado.horaDoDia = 0.27f;
            Estado.fome = Mathf.Max(5f, Estado.fome - 10f);
            Estado.sede = Mathf.Max(5f, Estado.sede - 15f);
            Avisar("Bom dia!");
            Salvar();
        }

        // ---------- Save ----------

        public void Salvar()
        {
            relogioSalvar = 0f;
            if (naoSalvarMais || Estado == null) return;

            Estado.posicaoJangada = jangada.transform.position;
            Estado.rumoJangada = jangada.transform.eulerAngles.y;
            Estado.ancorada = flutuacao.Ancorada;
            Estado.inventario = Inventario.ParaSalvar();
            Estado.tempoOndas = ondas.Tempo;
            Estado.jogadorNaJangada = jogador.NaJangada;
            Estado.posicaoJogadorLocal = jangada.transform.InverseTransformPoint(jogador.transform.position);
            Estado.posicaoJogadorMundo = jogador.transform.position;
            Estado.olharJogador = jogador.Yaw;

            try
            {
                // Escreve num arquivo novo e só então troca, para nunca ficar com um save pela metade.
                string temporario = CaminhoSave + ".tmp";
                File.WriteAllText(temporario, JsonUtility.ToJson(Estado));
                if (File.Exists(CaminhoSave)) File.Delete(CaminhoSave);
                File.Move(temporario, CaminhoSave);
            }
            catch (Exception erro)
            {
                Debug.LogWarning("Não consegui salvar o jogo: " + erro.Message);
            }
        }

        /// <summary>
        /// Lê o save. Devolve null quando não há save (jogo novo).
        /// <paramref name="falhou"/> fica true quando existe um save mas ele não pôde ser lido.
        /// </summary>
        private static EstadoJogo Carregar(out bool falhou)
        {
            falhou = false;
            string caminho = CaminhoSave;
            string temporario = caminho + ".tmp";
            try
            {
                // Se o programa fechou no meio da troca, o .tmp é o save mais novo e completo.
                // Ele vira o save oficial já, para o próximo save não escrever por cima da única cópia.
                if (!File.Exists(caminho) && File.Exists(temporario)) File.Move(temporario, caminho);
                if (!File.Exists(caminho)) return null;

                EstadoJogo estado = JsonUtility.FromJson<EstadoJogo>(File.ReadAllText(caminho));
                if (estado == null || estado.jangada == null || estado.jangada.celulas.Count == 0)
                {
                    throw new InvalidDataException("o save não tem jangada");
                }
                return estado;
            }
            catch (Exception erro)
            {
                falhou = true;
                Debug.LogWarning("Não consegui ler o save, começando um jogo novo: " + erro.Message);
                return null;
            }
        }

        /// <summary>
        /// O save existe mas não abriu: guarda o arquivo com outro nome antes que o jogo novo
        /// salve por cima. Se nem isso der certo, esta sessão não salva, para não apagar o progresso.
        /// </summary>
        private void GuardarSaveComProblema()
        {
            try
            {
                // O .tmp também: se ele não virou o save oficial, o próximo save escreveria por cima dele.
                string data = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                foreach (string arquivo in new[] { CaminhoSave, CaminhoSave + ".tmp" })
                {
                    if (!File.Exists(arquivo)) continue;
                    string copia = arquivo + ".problema-" + data;
                    File.Move(arquivo, copia);
                    Debug.LogWarning("O save com problema foi guardado em: " + copia);
                }
            }
            catch (Exception erro)
            {
                naoSalvarMais = true;
                Debug.LogWarning("Não consegui guardar o save com problema; esta sessão não vai salvar: " + erro.Message);
            }
        }

        /// <summary>Apaga o save e recomeça do zero.</summary>
        public void NovoJogo()
        {
            naoSalvarMais = true;
            if (!usarSave)
            {
                // Cena de teste: só recomeça, sem tocar no save de verdade.
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }
            try
            {
                if (File.Exists(CaminhoSave)) File.Delete(CaminhoSave);
                if (File.Exists(CaminhoSave + ".tmp")) File.Delete(CaminhoSave + ".tmp");
            }
            catch (Exception erro)
            {
                Debug.LogWarning("Não consegui apagar o save: " + erro.Message);
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
