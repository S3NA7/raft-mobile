using System.Collections.Generic;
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
    /// Modo construção (V1-02): o jogador mira com o centro da tela e o fantasma encaixa no lugar possível mais perto.
    /// Verde pode; vermelho não pode, com o motivo em uma palavra. Também remove (devolvendo o material) e pinta.
    /// O custo só é cobrado ao confirmar e pode vir dos baús próximos. Estações precisam do item já feito.
    /// </summary>
    [DefaultExecutionOrder(65)]
    public class ConstrutorJogador : MonoBehaviour
    {
        public enum ModoConstrutor { Construir, Remover, Pintar }

        private const string Fundacao = "fundacao";
        private const string IdFarol = "farol";

        private static OpcaoConstrucao[] opcoes;
        private static int versaoOpcoes = -1;

        /// <summary>Fundação e estações. As outras peças estão em <see cref="BancoPecas.Todas"/>.</summary>
        public static OpcaoConstrucao[] Opcoes
        {
            get
            {
                if (opcoes != null && versaoOpcoes == Textos.Versao) return opcoes;
                versaoOpcoes = Textos.Versao;
                return opcoes = CriarOpcoes();
            }
        }

        private static OpcaoConstrucao[] CriarOpcoes() => new[]
        {
            new OpcaoConstrucao(Fundacao, Textos.T("construcao.fundacao")),
            new OpcaoConstrucao("purificador", Textos.T("construcao.purificador")),
            new OpcaoConstrucao("grelha", Textos.T("construcao.grelha")),
            new OpcaoConstrucao("rede", Textos.T("construcao.rede")),
            new OpcaoConstrucao("horta", Textos.T("construcao.horta")),
            new OpcaoConstrucao("vela", Textos.T("construcao.vela")),
            new OpcaoConstrucao("ancora", Textos.T("construcao.ancora")),
            new OpcaoConstrucao("canhao", Textos.T("construcao.canhao")),
            new OpcaoConstrucao("cama", Textos.T("construcao.cama")),
            new OpcaoConstrucao(BausDaJangada.Pequeno, Textos.T("construcao.bau_pequeno")),
            new OpcaoConstrucao(BausDaJangada.Grande, Textos.T("construcao.bau_grande")),
            new OpcaoConstrucao(IdFarol, Textos.T("construcao.farol")), // E12: Farol de Resgate (o final)
        };

        [SerializeField] private MonoBehaviour jogador;
        private MonoBehaviour jogadorVinculado;
        private IJogadorLocal jogadorLocal;
        private IJogadorLocal JogadorLocal
        {
            get
            {
                if (jogador == null) return null; // inclui objetos destruídos do Unity
                if (!ReferenceEquals(jogadorVinculado, jogador))
                {
                    jogadorVinculado = jogador;
                    jogadorLocal = jogador as IJogadorLocal;
                }
                return jogadorLocal;
            }
        }
        [SerializeField] private Jangada jangada;
        [Tooltip("Distância máxima para construir, em metros.")]
        [SerializeField] private float alcance = 7f;

        // P3-06: o fantasma é a própria peça com o material Jogo/Fantasma. É criado uma vez por tipo e reaproveitado.
        private readonly Dictionary<string, GameObject> fantasmas = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, DesenhoFantasma[]> desenhos = new Dictionary<string, DesenhoFantasma[]>();

        /// <summary>As duas listas de materiais ficam prontas: ler sharedMaterials a cada troca de cor criava lixo.</summary>
        private sealed class DesenhoFantasma
        {
            public readonly Renderer desenho;
            public readonly Material[] verde, vermelho;

            public DesenhoFantasma(Renderer desenho, Material materialVerde, Material materialVermelho)
            {
                this.desenho = desenho;
                verde = new Material[desenho.sharedMaterials.Length];
                vermelho = new Material[verde.Length];
                for (int i = 0; i < verde.Length; i++)
                {
                    verde[i] = materialVerde;
                    vermelho[i] = materialVermelho;
                }
            }
        }

        private Material fantasmaVerde, fantasmaVermelho;
        private GameObject fantasmaAtivo;
        private string tipoAtivo;
        private int validadeMostrada = -1;

        // Alvo do quadro.
        private bool temAlvo;
        private LugarPeca lugar;
        private Vector2Int celula;
        private int andar, lado, giro;
        private int giroDecoracao; // passos de 15°
        private float decoracaoX, decoracaoZ;
        private DecoracaoLivre decoracaoAlvo;
        private PecaConstruida pecaAlvo;
        private DadosEstacao estacaoAlvo;

        public bool Ativo { get; private set; }
        public string Opcao { get; private set; } = Fundacao;
        public ModoConstrutor Modo { get; private set; }
        public int CorPintura { get; private set; } = 1;
        public bool AlvoValido { get; private set; }
        /// <summary>Por que não dá, em uma palavra (null quando dá). Ao remover, avisa quantas peças caem junto.</summary>
        public string TextoMotivo { get; private set; }

        private bool EhPeca => BancoPecas.De(Opcao) != null;
        private bool EhDecoracao => BancoDecoracoes.De(Opcao) != null;
        private bool EhEstacao => Opcao != Fundacao && !EhPeca && !EhDecoracao;

        /// <summary>O botão de girar (90° nas peças, 15° na decoração) só aparece quando a direção é do jogador.</summary>
        public bool PodeGirar => Modo == ModoConstrutor.Construir &&
            (Opcao == TiposPeca.Escada || Opcao == TiposPeca.EscadaMao || Opcao == TiposPeca.TelhadoInclinado || EhDecoracao);

        private void Awake()
        {
            if (jangada == null) jangada = FindAnyObjectByType<Jangada>();
            var baseFantasma = Resources.Load<Material>("MaterialFantasma");
            if (baseFantasma == null) return;
            fantasmaVerde = new Material(baseFantasma);
            fantasmaVerde.SetColor("_Cor", new Color(0.4f, 1f, 0.55f));
            fantasmaVermelho = new Material(baseFantasma);
            fantasmaVermelho.SetColor("_Cor", new Color(1f, 0.38f, 0.32f));
        }

        private void OnDestroy()
        {
            if (Ativo) Entrada.ModoConstrucao = false;
            if (fantasmaVerde != null) Destroy(fantasmaVerde);
            if (fantasmaVermelho != null) Destroy(fantasmaVermelho);
            foreach (GameObject f in fantasmas.Values) if (f != null) Destroy(f);
        }

        // ---------- Painel ----------

        public void Ativar(bool ativo)
        {
            Ativo = ativo;
            Entrada.ModoConstrucao = ativo;
            if (ativo) return;
            temAlvo = AlvoValido = false;
            TextoMotivo = null;
            MostrarFantasma(null);
        }

        public void Alternar() => Ativar(!Ativo);

        public void Escolher(string id)
        {
            Opcao = id;
            Modo = ModoConstrutor.Construir;
        }

        public void DefinirModo(ModoConstrutor modo) => Modo = modo;
        public void DefinirCor(int cor) => CorPintura = Mathf.Clamp(cor, 0, PaletaPintura.Quantidade - 1);
        public void Girar()
        {
            if (EhDecoracao) giroDecoracao = (giroDecoracao + 1) % Mathf.RoundToInt(360f / LogicaDecoracao.PassoGiro);
            else giro = (giro + 1) % 4;
        }

        // ---------- Custo ----------

        private readonly Dictionary<string, Ingrediente[]> custos = new Dictionary<string, Ingrediente[]>();

        /// <summary>O que a opção gasta (o mesmo vetor a cada chamada, sem lixo). A pintura usa o id da tinta.</summary>
        public Ingrediente[] CustoDe(string id)
        {
            if (string.IsNullOrEmpty(id)) return System.Array.Empty<Ingrediente>();
            PecaDefinicao peca = BancoPecas.De(id);
            if (peca != null) return peca.custo;
            DecoracaoDefinicao decoracao = BancoDecoracoes.De(id);
            if (decoracao != null) return decoracao.custo;
            if (custos.TryGetValue(id, out Ingrediente[] custo)) return custo;
            Balanceamento b = Balanceamento.Atual;
            custo = id == Fundacao
                ? new[] { new Ingrediente("tabua", b.fundacaoTabuas), new Ingrediente("plastico", b.fundacaoPlasticos) }
                : new[] { new Ingrediente(id, 1) };
            custos[id] = custo;
            return custo;
        }

        private bool TemCusto(Ingrediente[] custo)
        {
            Inventario inventario = Partida.Instancia.Inventario;
            for (int i = 0; i < custo.Length; i++)
                if (inventario.QuantidadeComBaus(custo[i].id) < custo[i].quantidade) return false;
            return true;
        }

        private bool Pagar(Ingrediente[] custo)
        {
            if (!TemCusto(custo)) return false;
            for (int i = 0; i < custo.Length; i++) Partida.Instancia.Inventario.RemoverComBaus(custo[i].id, custo[i].quantidade);
            return true;
        }

        private static void Devolver(Ingrediente[] custo)
        {
            for (int i = 0; i < custo.Length; i++) Partida.Instancia.Inventario.Adicionar(custo[i].id, custo[i].quantidade);
        }

        // ---------- Mira ----------

        private void Update()
        {
            if (!Ativo) return;
            CalcularAlvo();
            AtualizarFantasma();
            if (Entrada.ConfirmarConstrucao) Confirmar();
        }

        private void CalcularAlvo()
        {
            temAlvo = AlvoValido = false;
            TextoMotivo = null;
            pecaAlvo = null;
            estacaoAlvo = null;
            decoracaoAlvo = null;
            if (Partida.Instancia == null || JogadorLocal == null || jangada == null) return;
            Transform cabeca = JogadorLocal.Cabeca;
            Vector3 origem = jangada.transform.InverseTransformPoint(cabeca.position);
            Vector3 direcao = jangada.transform.InverseTransformDirection(cabeca.forward);

            if (Modo != ModoConstrutor.Construir) MirarExistente(origem, direcao);
            else if (Opcao == Fundacao) MirarFundacao(origem, direcao);
            else if (EhPeca) MirarPecaNova(origem, direcao);
            else if (EhDecoracao) MirarDecoracaoNova(origem, direcao);
            else MirarEstacaoNova(origem, direcao);
        }

        private void Avaliar(MotivoConstrucao motivo, Ingrediente[] custo)
        {
            temAlvo = true;
            bool pagavel = TemCusto(custo);
            AlvoValido = motivo == MotivoConstrucao.Pode && pagavel;
            TextoMotivo = motivo != MotivoConstrucao.Pode ? NomeMotivo(motivo) : pagavel ? null : TextoMaterial;
        }

        private void MirarFundacao(Vector3 origem, Vector3 direcao)
        {
            if (!NoPlano(origem, direcao, 0f, out Vector3 ponto)) return;
            celula = jangada.CelulaDaPosicaoLocal(ponto);
            andar = 0;
            Avaliar(LogicaConstrucao3D.ValidarFundacao(jangada.Mapa, celula.x, celula.y), CustoDe(Fundacao));
        }

        private void MirarPecaNova(Vector3 origem, Vector3 direcao)
        {
            if (!LogicaConstrucao3D.Mirar(jangada.Mapa, Opcao, giro, origem, direcao, alcance, out lugar, out MotivoConstrucao motivo)) return;
            if (motivo == MotivoConstrucao.Pode && LogicaDecoracao.ConflitaComPeca(jangada.Mapa, BancoDecoracoes.Medidas, lugar))
                motivo = MotivoConstrucao.Ocupado;
            Avaliar(motivo, CustoDe(Opcao));
        }

        private void MirarDecoracaoNova(Vector3 origem, Vector3 direcao)
        {
            if (!LogicaDecoracao.Mirar(jangada.Mapa, origem, direcao, alcance, out decoracaoX, out andar, out decoracaoZ)) return;
            Avaliar(LogicaDecoracao.Validar(jangada.Mapa, BancoDecoracoes.Medidas, Opcao, decoracaoX, andar, decoracaoZ,
                LogicaDecoracao.Giro(giroDecoracao)), CustoDe(Opcao));
        }

        private void MirarEstacaoNova(Vector3 origem, Vector3 direcao)
        {
            // O primeiro piso que a mira encontra, de cima para baixo; sem piso, o plano do andar de baixo.
            bool achou = false;
            for (int a = MedidasJangada.MaximoAndares - 1; a >= 0 && !achou; a--)
            {
                if (!NoPlano(origem, direcao, a * MedidasJangada.AlturaAndar, out Vector3 ponto)) continue;
                Vector2Int c = jangada.CelulaDaPosicaoLocal(ponto);
                if (a > 0 && !jangada.Mapa.TemPiso(c.x, a, c.y)) continue;
                achou = true;
                celula = c;
                andar = a;
                lado = -1;
                if (NaBorda(Opcao)) lado = BordaMaisPerto(ponto.x / jangada.TamanhoCelula - c.x, ponto.z / jangada.TamanhoCelula - c.y);
            }
            if (!achou) return;
            MotivoConstrucao motivo = LogicaConstrucao3D.ValidarEstacao(jangada.Mapa, celula.x, andar, celula.y);
            if (motivo == MotivoConstrucao.Pode &&
                LogicaDecoracao.OcupaCelula(jangada.Mapa, BancoDecoracoes.Medidas, celula.x, andar, celula.y)) motivo = MotivoConstrucao.Ocupado;
            if (motivo == MotivoConstrucao.Pode && NaBorda(Opcao) && (andar > 0 || lado < 0)) motivo = MotivoConstrucao.SemEspaco;
            if (motivo == MotivoConstrucao.Pode && PrecisaDeCeu(Opcao) && TemCobertura()) motivo = MotivoConstrucao.SemEspaco;
            Avaliar(motivo, CustoDe(Opcao));
        }

        private void MirarExistente(Vector3 origem, Vector3 direcao)
        {
            float distanciaEstacao = float.PositiveInfinity;
            if (Modo == ModoConstrutor.Remover) estacaoAlvo = EstacaoNaMira(origem, direcao, out distanciaEstacao);
            if (LogicaConstrucao3D.MirarPeca(jangada.Mapa, origem, direcao, alcance, out int id))
            {
                pecaAlvo = jangada.Dados.Peca(id);
                if (pecaAlvo != null)
                {
                    lugar = new LugarPeca(pecaAlvo.tipo, pecaAlvo.x, pecaAlvo.andar, pecaAlvo.z, pecaAlvo.lado, pecaAlvo.giro);
                    LogicaConstrucao3D.Centro(lugar, out Vector3 centro, out _);
                    if (estacaoAlvo != null && distanciaEstacao < (centro - origem).magnitude) pecaAlvo = null;
                    else estacaoAlvo = null;
                }
            }
            // A decoração fica na frente do piso e da parede que o raio acerta; contra uma estação, vale a mais perto.
            if (Modo == ModoConstrutor.Remover && LogicaDecoracao.MirarExistente(jangada.Mapa, BancoDecoracoes.Medidas, origem, direcao,
                    alcance, out int idDecoracao, out float distanciaDecoracao) &&
                (estacaoAlvo == null || distanciaDecoracao < distanciaEstacao))
            {
                decoracaoAlvo = jangada.Decoracao(idDecoracao);
                if (decoracaoAlvo != null)
                {
                    pecaAlvo = null;
                    estacaoAlvo = null;
                }
            }
            if (pecaAlvo == null && estacaoAlvo == null && decoracaoAlvo == null) return;
            temAlvo = true;
            if (Modo == ModoConstrutor.Remover)
            {
                AlvoValido = true;
                TextoMotivo = pecaAlvo != null ? AvisoDeQueda(pecaAlvo.id) : null;
                return;
            }
            string tinta = PaletaPintura.IdTinta(CorPintura);
            bool temTinta = tinta == null || TemCusto(CustoDe(tinta));
            AlvoValido = temTinta && pecaAlvo.cor != CorPintura;
            if (!temTinta) TextoMotivo = TextoMaterial;
        }

        private bool NoPlano(Vector3 origem, Vector3 direcao, float altura, out Vector3 ponto)
        {
            ponto = default;
            if (direcao.y > -0.05f) return false;
            float distancia = (altura - origem.y) / direcao.y;
            if (distancia < 0f || distancia > alcance) return false;
            ponto = origem + direcao * distancia;
            return true;
        }

        private DadosEstacao EstacaoNaMira(Vector3 origem, Vector3 direcao, out float distancia)
        {
            distancia = alcance;
            DadosEstacao achada = null;
            List<DadosEstacao> estacoes = jangada.Dados.estacoes;
            for (int i = 0; i < estacoes.Count; i++)
            {
                DadosEstacao e = estacoes[i];
                if (e.tipo == IdFarol) continue; // o núcleo é único: o farol não sai do lugar
                Vector3 centro = jangada.PosicaoLocal(new Vector2Int(e.x, e.z), e.andar) + Vector3.up * 0.45f;
                float ao = Vector3.Dot(centro - origem, direcao);
                if (ao < 0f || ao >= distancia || (origem + direcao * ao - centro).sqrMagnitude > 0.55f * 0.55f) continue;
                distancia = ao;
                achada = e;
            }
            return achada;
        }

        /// <summary>Estações presas na borda, apontando para a água (só no andar das fundações).</summary>
        private static bool NaBorda(string tipo) => tipo == "rede" || tipo == "ancora" || tipo == "canhao";

        /// <summary>Vela e farol não funcionam embaixo de piso nem de telhado.</summary>
        private static bool PrecisaDeCeu(string tipo) => tipo == "vela" || tipo == IdFarol;

        private bool TemCobertura()
        {
            for (int nivel = andar + 1; nivel <= MedidasJangada.MaximoAndares; nivel++)
                if (jangada.Mapa.Superficie(celula.x, nivel, celula.y) != null) return true;
            return false;
        }

        /// <summary>Borda virada para a água mais perto da mira (0 = +Z, 1 = +X, 2 = −Z, 3 = −X) ou -1.</summary>
        private int BordaMaisPerto(float fx, float fz)
        {
            int melhor = -1;
            float menor = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                if (jangada.Ocupada(celula + Jangada.Direcao(i))) continue;
                float distancia = i == 0 ? 1f - fz : i == 1 ? 1f - fx : i == 2 ? fz : fx;
                if (distancia >= menor) continue;
                menor = distancia;
                melhor = i;
            }
            return melhor;
        }

        // ---------- Textos (montados só quando mudam, sem lixo por quadro) ----------

        private static readonly string[] motivos = new string[6];
        private static string textoMaterial;
        private static int versaoMotivos = -1;
        private int quedaId = -1, quedaVersao = -1, quedaQuantidade = -1;
        private int pecasNaUltimaConta = -1;
        private string textoQueda;

        private static void GarantirMotivos()
        {
            if (versaoMotivos == Textos.Versao) return;
            versaoMotivos = Textos.Versao;
            for (int i = 0; i < motivos.Length; i++)
                motivos[i] = Textos.T("construcao.motivo." + ((MotivoConstrucao)i).ToString().ToLowerInvariant());
            textoMaterial = Textos.T("construcao.motivo.material");
        }

        private static string TextoMaterial
        {
            get { GarantirMotivos(); return textoMaterial; }
        }

        private static string NomeMotivo(MotivoConstrucao motivo)
        {
            GarantirMotivos();
            return motivos[(int)motivo];
        }

        /// <summary>A cascata só é recalculada quando a mira muda de peça ou a jangada muda.</summary>
        private string AvisoDeQueda(int id)
        {
            int total = jangada.Dados.pecas.Count;
            if (id == quedaId && total == pecasNaUltimaConta && quedaVersao == Textos.Versao) return textoQueda;
            quedaId = id;
            pecasNaUltimaConta = total;
            int caem = jangada.QuantasCaem(id);
            if (caem != quedaQuantidade || quedaVersao != Textos.Versao || textoQueda == null)
                textoQueda = caem > 0 ? Textos.F("construcao.cai", caem) : null;
            quedaQuantidade = caem;
            quedaVersao = Textos.Versao;
            return textoQueda;
        }

        // ---------- Fantasma ----------

        private void AtualizarFantasma()
        {
            if (!temAlvo) { MostrarFantasma(null); return; }

            string tipo;
            Vector3 local;
            Quaternion rotacao;
            if (Modo != ModoConstrutor.Construir && decoracaoAlvo != null)
            {
                tipo = decoracaoAlvo.tipo;
                local = jangada.PosicaoDaDecoracao(decoracaoAlvo.x, decoracaoAlvo.andar, decoracaoAlvo.z);
                rotacao = Quaternion.Euler(0f, decoracaoAlvo.giro, 0f);
            }
            else if (Modo == ModoConstrutor.Construir && EhDecoracao)
            {
                tipo = Opcao;
                local = jangada.PosicaoDaDecoracao(decoracaoX, andar, decoracaoZ);
                rotacao = Quaternion.Euler(0f, LogicaDecoracao.Giro(giroDecoracao), 0f);
            }
            else if (Modo != ModoConstrutor.Construir && estacaoAlvo != null)
            {
                tipo = estacaoAlvo.tipo;
                local = jangada.PosicaoLocal(new Vector2Int(estacaoAlvo.x, estacaoAlvo.z), estacaoAlvo.andar);
                rotacao = NaBorda(tipo) ? Quaternion.Euler(0f, estacaoAlvo.angulo, 0f) : Quaternion.identity;
            }
            else if (Modo != ModoConstrutor.Construir || EhPeca)
            {
                tipo = lugar.tipo;
                LogicaConstrucao3D.Centro(lugar, out local, out float graus);
                rotacao = Quaternion.Euler(0f, graus, 0f);
            }
            else
            {
                tipo = Opcao;
                local = jangada.PosicaoLocal(celula, andar);
                if (Opcao == Fundacao) local.y = 0.02f;
                rotacao = EhEstacao && NaBorda(Opcao) ? Quaternion.Euler(0f, Mathf.Max(lado, 0) * 90f, 0f) : Quaternion.identity;
            }

            MostrarFantasma(tipo);
            if (fantasmaAtivo == null) return;
            fantasmaAtivo.transform.SetPositionAndRotation(jangada.transform.TransformPoint(local), jangada.transform.rotation * rotacao);
            // Um pouco maior que a peça que já existe, para não piscar contra ela.
            fantasmaAtivo.transform.localScale = Vector3.one * (Modo == ModoConstrutor.Construir ? 1f : 1.02f);
            PintarFantasma(AlvoValido && Modo != ModoConstrutor.Remover);
        }

        private void MostrarFantasma(string tipo)
        {
            if (tipoAtivo == tipo) return;
            if (fantasmaAtivo != null) fantasmaAtivo.SetActive(false);
            tipoAtivo = tipo;
            validadeMostrada = -1;
            fantasmaAtivo = tipo != null ? Fantasma(tipo) : null;
            if (fantasmaAtivo != null) fantasmaAtivo.SetActive(true);
        }

        private GameObject Fantasma(string tipo)
        {
            if (fantasmaVerde == null) return null;
            if (fantasmas.TryGetValue(tipo, out GameObject pronto)) return pronto;
            GameObject copia = null;
            if (TiposPecaConhecido(tipo)) copia = FabricaConstrucao.CriarModelo(tipo, null);
            else if (BancoDecoracoes.De(tipo) != null) copia = FabricaDecoracao.CriarModelo(tipo, null);
            else
            {
                var modelo = Resources.Load<GameObject>(tipo == Fundacao ? "Modelos/Jangada/Fundacao_A" : "Modelos/Estacoes/" + tipo);
                copia = modelo != null ? Instantiate(modelo) : FabricaVisual.CriarEstacao(tipo, null);
            }
            copia.name = "Fantasma " + tipo;
            foreach (var canhao in copia.GetComponentsInChildren<Jogo.Combate.CanhaoJangada>(true))
            { canhao.enabled = false; Destroy(canhao); }
            foreach (Collider c in copia.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false; // Destroy só vale no fim do quadro
                Destroy(c);
            }
            foreach (Transform parte in copia.GetComponentsInChildren<Transform>(true)) parte.gameObject.SetActive(true); // broto e pano aparecem
            Renderer[] lista = copia.GetComponentsInChildren<Renderer>(true);
            var prontos = new DesenhoFantasma[lista.Length];
            for (int i = 0; i < lista.Length; i++)
            {
                lista[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                prontos[i] = new DesenhoFantasma(lista[i], fantasmaVerde, fantasmaVermelho);
            }
            desenhos[tipo] = prontos;
            copia.SetActive(false);
            fantasmas[tipo] = copia;
            return copia;
        }

        private static bool TiposPecaConhecido(string tipo) => BancoPecas.De(tipo) != null;

        private void PintarFantasma(bool valido)
        {
            int validade = valido ? 1 : 0;
            if (validade == validadeMostrada || !desenhos.TryGetValue(tipoAtivo, out DesenhoFantasma[] lista)) return;
            validadeMostrada = validade;
            for (int i = 0; i < lista.Length; i++)
                lista[i].desenho.sharedMaterials = valido ? lista[i].verde : lista[i].vermelho;
        }

        // ---------- Confirmar ----------

        public void Confirmar()
        {
            Partida partida = Partida.Instancia;
            if (!Ativo || partida == null) return;
            CalcularAlvo(); // revalida o lugar antes de cobrar
            if (!temAlvo || !AlvoValido)
            {
                partida.Avisar(Modo == ModoConstrutor.Construir && EhEstacao && !TemCusto(CustoDe(Opcao))
                    ? Textos.F("aviso.fazer_mochila", BancoItens.Nome(Opcao))
                    : TextoMotivo ?? Textos.T("aviso.construcao_invalida"));
                return;
            }
            bool mudou = Modo == ModoConstrutor.Remover ? Remover(partida)
                : Modo == ModoConstrutor.Pintar ? Pintar()
                : Construir(partida);
            if (mudou) partida.PedirSave();
        }

        private bool Construir(Partida partida)
        {
            Ingrediente[] custo = CustoDe(Opcao);
            if (!Pagar(custo)) return false;
            bool feito;
            if (Opcao == Fundacao) feito = jangada.AdicionarFundacao(celula);
            else if (EhPeca) feito = jangada.AdicionarPeca(lugar) != null;
            else if (EhDecoracao)
                feito = jangada.AdicionarDecoracao(Opcao, decoracaoX, andar, decoracaoZ, LogicaDecoracao.Giro(giroDecoracao)) != null;
            else
            {
                feito = jangada.AdicionarEstacao(celula, Opcao, NaBorda(Opcao) ? lado * 90f : 0f, andar);
                if (feito && Opcao == "cama") partida.DefinirCama(celula, andar);
            }
            if (!feito) Devolver(custo);
            return feito;
        }

        private bool Remover(Partida partida)
        {
            if (decoracaoAlvo != null) return jangada.RemoverDecoracao(decoracaoAlvo.id);
            if (estacaoAlvo == null) return pecaAlvo != null && jangada.RemoverPeca(pecaAlvo.id) > 0;
            if (BausDaJangada.EhBau(estacaoAlvo.tipo) && BauTemItens(estacaoAlvo))
            {
                partida.Avisar(Textos.T("aviso.bau_com_itens"));
                return false;
            }
            return jangada.RemoverEstacao(new Vector2Int(estacaoAlvo.x, estacaoAlvo.z), estacaoAlvo.andar);
        }

        private static bool BauTemItens(DadosEstacao bau)
        {
            for (int i = 0; i < bau.bau.Count; i++) if (!bau.bau[i].Vazio) return true;
            return false;
        }

        private bool Pintar()
        {
            string tinta = PaletaPintura.IdTinta(CorPintura);
            if (pecaAlvo == null || (tinta != null && !Pagar(CustoDe(tinta)))) return false;
            if (jangada.PintarPeca(pecaAlvo.id, CorPintura)) return true;
            if (tinta != null) Devolver(CustoDe(tinta));
            return false;
        }
    }
}
