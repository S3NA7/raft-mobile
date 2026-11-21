using Jogo.Core;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>Uma opção do painel Construir.</summary>
    public readonly struct OpcaoConstrucao
    {
        public readonly string id;
        public readonly string nome;

        public OpcaoConstrucao(string id, string nome)
        {
            this.id = id;
            this.nome = nome;
        }
    }

    /// <summary>
    /// Modo construção: mostra a peça "fantasma" onde o jogador mira (verde = pode,
    /// vermelho = não pode) e constrói ao confirmar. O custo só é cobrado na hora de confirmar.
    /// Fundação e parede custam materiais; estações precisam do item feito na mochila.
    /// </summary>
    [DefaultExecutionOrder(65)]
    public class ConstrutorJogador : MonoBehaviour
    {
        public static readonly OpcaoConstrucao[] Opcoes =
        {
            new OpcaoConstrucao("fundacao", "Fundação"),
            new OpcaoConstrucao("parede", "Parede"),
            new OpcaoConstrucao("purificador", "Purificador"),
            new OpcaoConstrucao("grelha", "Grelha"),
            new OpcaoConstrucao("rede", "Rede"),
            new OpcaoConstrucao("horta", "Horta"),
            new OpcaoConstrucao("vela", "Vela"),
            new OpcaoConstrucao("cama", "Cama"),
        };

        [SerializeField] private JogadorControle jogador;
        [SerializeField] private Jangada jangada;
        [Tooltip("Distância máxima para construir, em metros.")]
        [SerializeField] private float alcance = 7f;

        private GameObject fantasma;
        private MeshRenderer desenhoFantasma;
        private Material verde;
        private Material vermelho;
        private Vector2Int celula;
        private int lado;
        private bool temAlvo;

        public bool Ativo { get; private set; }
        public string Opcao { get; private set; } = "fundacao";
        public bool AlvoValido { get; private set; }

        private bool EhEstacao => Opcao != "fundacao" && Opcao != "parede";

        public string TextoCusto
        {
            get
            {
                Balanceamento b = Balanceamento.Atual;
                Inventario inventario = Partida.Instancia.Inventario;
                switch (Opcao)
                {
                    case "fundacao":
                        return $"{b.fundacaoTabuas} Tábua ({inventario.Quantidade("tabua")})  ·  {b.fundacaoPlasticos} Plástico ({inventario.Quantidade("plastico")})";
                    case "parede":
                        return $"{b.paredeTabuas} Tábua ({inventario.Quantidade("tabua")})  ·  {b.paredeCordas} Corda ({inventario.Quantidade("corda")})";
                    default:
                        return $"{BancoItens.Nome(Opcao)} na mochila: {inventario.Quantidade(Opcao)}";
                }
            }
        }

        private void Awake()
        {
            if (jangada == null) jangada = FindAnyObjectByType<Jangada>();
            fantasma = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fantasma.name = "Fantasma de construção";
            Destroy(fantasma.GetComponent<Collider>());
            desenhoFantasma = fantasma.GetComponent<MeshRenderer>();
            desenhoFantasma.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            verde = FabricaVisual.MaterialSemLuz(new Color(0.35f, 1f, 0.45f));
            vermelho = FabricaVisual.MaterialSemLuz(new Color(1f, 0.35f, 0.3f));
            fantasma.SetActive(false);
        }

        public void Ativar(bool ativo)
        {
            Ativo = ativo;
            if (!ativo) fantasma.SetActive(false);
        }

        public void Alternar() => Ativar(!Ativo);

        public void Escolher(string id) => Opcao = id;

        private void Update()
        {
            if (!Ativo) return;
            CalcularAlvo();
            AtualizarFantasma();
        }

        private void CalcularAlvo()
        {
            temAlvo = false;
            AlvoValido = false;

            // Onde a mira encontra o plano do piso da jangada.
            Transform cabeca = jogador.Cabeca;
            Vector3 origem = jangada.transform.InverseTransformPoint(cabeca.position);
            Vector3 direcao = jangada.transform.InverseTransformDirection(cabeca.forward);
            if (direcao.y > -0.05f) return;
            float distancia = -origem.y / direcao.y;
            if (distancia > alcance || distancia < 0f) return;

            Vector3 ponto = origem + direcao * distancia;
            celula = jangada.CelulaDaPosicaoLocal(ponto);
            temAlvo = true;

            // Posição dentro da célula (0 a 1) para descobrir a borda mais perto da mira.
            float t = jangada.TamanhoCelula;
            float fx = ponto.x / t - celula.x;
            float fz = ponto.z / t - celula.y;

            Inventario inventario = Partida.Instancia.Inventario;
            switch (Opcao)
            {
                case "fundacao":
                    AlvoValido = jangada.PodeColocarFundacao(celula);
                    break;

                case "parede":
                    lado = BordaMaisPerto(fx, fz, -1);
                    AlvoValido = jangada.PodeColocarParede(celula, lado);
                    break;

                case "rede":
                    // A rede vai numa fundação da borda, apontando para a água.
                    lado = BordaMaisPerto(fx, fz, 0);
                    AlvoValido = lado >= 0 && jangada.PodeColocarEstacao(celula) && inventario.Tem("rede");
                    break;

                default:
                    AlvoValido = jangada.PodeColocarEstacao(celula) && inventario.Tem(Opcao);
                    break;
            }
        }

        /// <summary>
        /// Borda da célula mais perto do ponto mirado (0 = +Z, 1 = +X, 2 = -Z, 3 = -X).
        /// Com <paramref name="soLadosLivres"/> = 0, só considera bordas viradas para a água (-1 se não houver).
        /// </summary>
        private int BordaMaisPerto(float fx, float fz, int soLadosLivres)
        {
            float[] distancias = { 1f - fz, 1f - fx, fz, fx };
            int melhor = -1;
            float menor = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                if (soLadosLivres == 0 && jangada.Ocupada(celula + Jangada.Direcao(i))) continue;
                if (distancias[i] < menor)
                {
                    menor = distancias[i];
                    melhor = i;
                }
            }
            return melhor;
        }

        private void AtualizarFantasma()
        {
            if (!temAlvo)
            {
                fantasma.SetActive(false);
                return;
            }

            fantasma.SetActive(true);
            float t = jangada.TamanhoCelula;
            Vector3 local = jangada.PosicaoLocal(celula);
            Quaternion rotacao = Quaternion.identity;

            switch (Opcao)
            {
                case "fundacao":
                    fantasma.transform.localScale = new Vector3(t * 0.95f, 0.1f, t * 0.95f);
                    local.y = -0.04f;
                    break;
                case "parede":
                    fantasma.transform.localScale = new Vector3(t, 1.3f, 0.1f);
                    local += new Vector3(Jangada.Direcao(lado).x, 0f, Jangada.Direcao(lado).y) * (t * 0.5f);
                    local.y = 0.65f;
                    rotacao = lado == 1 || lado == 3 ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                    break;
                case "rede":
                    fantasma.transform.localScale = new Vector3(1.3f, 0.8f, 0.6f);
                    if (lado >= 0) local += new Vector3(Jangada.Direcao(lado).x, 0f, Jangada.Direcao(lado).y) * (t * 0.5f + 0.3f);
                    local.y = 0.2f;
                    rotacao = Quaternion.Euler(0f, lado * 90f, 0f);
                    break;
                default:
                    fantasma.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
                    local.y = 0.36f;
                    break;
            }

            fantasma.transform.SetPositionAndRotation(jangada.transform.TransformPoint(local), jangada.transform.rotation * rotacao);
            desenhoFantasma.sharedMaterial = AlvoValido ? verde : vermelho;
        }

        public void Confirmar()
        {
            Partida partida = Partida.Instancia;
            if (!Ativo) return;
            if (!temAlvo || !AlvoValido)
            {
                partida.Avisar(EhEstacao && !partida.Inventario.Tem(Opcao)
                    ? "Faça " + BancoItens.Nome(Opcao) + " na mochila"
                    : "Não dá para construir aí");
                return;
            }

            Inventario inventario = partida.Inventario;
            Balanceamento b = Balanceamento.Atual;
            switch (Opcao)
            {
                case "fundacao":
                    if (!Pagar(inventario, "tabua", b.fundacaoTabuas, "plastico", b.fundacaoPlasticos, partida)) return;
                    jangada.AdicionarFundacao(celula);
                    break;

                case "parede":
                    if (!Pagar(inventario, "tabua", b.paredeTabuas, "corda", b.paredeCordas, partida)) return;
                    jangada.AdicionarParede(celula, lado);
                    break;

                default:
                    inventario.Remover(Opcao);
                    float angulo = Opcao == "rede" ? lado * 90f : 0f;
                    jangada.AdicionarEstacao(celula, Opcao, angulo);
                    if (Opcao == "cama") partida.DefinirCama(celula);
                    break;
            }
            partida.Salvar();
        }

        private static bool Pagar(Inventario inventario, string idA, int qtdA, string idB, int qtdB, Partida partida)
        {
            if (!inventario.Tem(idA, qtdA) || !inventario.Tem(idB, qtdB))
            {
                partida.Avisar($"Faltam materiais: {qtdA} {BancoItens.Nome(idA)} e {qtdB} {BancoItens.Nome(idB)}");
                return false;
            }
            inventario.Remover(idA, qtdA);
            inventario.Remover(idB, qtdB);
            return true;
        }
    }
}
