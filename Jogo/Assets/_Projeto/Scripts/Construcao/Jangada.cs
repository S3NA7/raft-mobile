using System;
using Jogo.Combate;
using Jogo.Interacao;
using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// A jangada é uma grade de peças: fundações nas células, paredes nas bordas e
    /// estações em cima das fundações. Cada peça fica em coordenadas locais e a jangada
    /// inteira se move como um conjunto. Os dados ficam em <see cref="DadosJangada"/>.
    /// </summary>
    public partial class Jangada : MonoBehaviour
    {
        public const string TipoFundacao = "fundacao";

        [Tooltip("Tamanho de cada quadrado da grade, em metros. Precisa bater com o tamanho do prefab da fundação.")]
        [SerializeField, Min(0.5f)] private float tamanhoCelula = 1.5f;

        [Tooltip("Peça de piso usada em cada célula.")]
        [SerializeField] private GameObject prefabFundacao;

        [Tooltip("Células da jangada. Se estiver vazio ao começar, cria a jangada inicial 2x2.")]
        [SerializeField] private DadosJangada dados = new DadosJangada();

        private readonly Dictionary<Vector2Int, GameObject> fundacoes = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<Vector2Int, GameObject> estacoes = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<int, GameObject> objetosPecas = new Dictionary<int, GameObject>(); // id da peça → objeto
        private CombinadorMalhasJangada combinador;
        private bool iniciada;

        public float TamanhoCelula => tamanhoCelula;
        public DadosJangada Dados => dados;
        public int QuantidadeFundacoes => dados.celulas.Count;
        public bool TemAncora => RegrasAncora.TemEstacao(dados);
        public bool PodeColocarAncora(Vector2Int celula, int lado) => lado >= 0 && lado < 4 &&
            PodeColocarEstacao(celula) && !Ocupada(celula + Direcao(lado));
        public CombinadorMalhasJangada Combinador => combinador;

        /// <summary>Retângulo ocupado pela jangada no espaço local (x = X, y = Z). Usado pela flutuação.</summary>
        public Rect Limites { get; private set; }

        /// <summary>Empurrão das velas içadas neste momento (m/s, no mundo).</summary>
        public Vector3 ImpulsoVelas { get; private set; }

        /// <summary>Avisa quando uma peça é colocada ou destruída.</summary>
        public event Action Mudou;

        private void Awake()
        {
            GarantirCombinador();
        }

        private CombinadorMalhasJangada GarantirCombinador()
        {
            if (combinador == null) TryGetComponent(out combinador);
            if (combinador == null) combinador = gameObject.AddComponent<CombinadorMalhasJangada>();
            return combinador;
        }

        /// <summary>Retira ou devolve uma fundação da malha combinada (ex.: enquanto pisca com MaterialPropertyBlock).</summary>
        public void DefinirFundacaoDestacada(Vector2Int celula, bool destacada)
        {
            if (fundacoes.TryGetValue(celula, out GameObject fundacao))
            {
                GarantirCombinador().DefinirPecaDestacada(fundacao, destacada);
            }
        }

        /// <summary>Avisa o combinador se o visual de uma fundação mudou (ex.: recebeu ou limpou MaterialPropertyBlock).</summary>
        public void NotificarVisualFundacaoMudou(Vector2Int celula)
        {
            if (fundacoes.TryGetValue(celula, out GameObject fundacao))
            {
                GarantirCombinador().NotificarMudancaVisualPeca(fundacao);
            }
        }

        /// <summary>Troca os dados (usado ao carregar o save). Chame antes do Start.</summary>
        public void DefinirDados(DadosJangada novos)
        {
            dados = novos ?? new DadosJangada();
            vidasFundacoes.Clear();
            ArmazemSave.PrepararConstrucao(dados);
            if (iniciada) ReconstruirPecas();
        }

        private void Start()
        {
            if (dados.celulas.Count == 0) CriarJangadaInicial();
            ReconstruirPecas();
            iniciada = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (DadosEstacao estacao in dados.estacoes) Estacoes.Atualizar(this, estacao, dt);
            CalcularImpulsoVelas();
        }

        private void CalcularImpulsoVelas()
        {
            Partida partida = Partida.Instancia;
            if (partida == null)
            {
                ImpulsoVelas = Vector3.zero;
                return;
            }

            Balanceamento b = Balanceamento.Atual;
            Vector3 vento = partida.Vento;
            Vector3 total = Vector3.zero;
            foreach (DadosEstacao estacao in dados.estacoes)
            {
                if (estacao.tipo != "vela" || !estacao.ativa) continue;
                Vector3 direcao = Quaternion.Euler(0f, estacao.angulo, 0f) * Vector3.forward;
                // Com o vento a favor anda bem; contra o vento, quase nada.
                float aproveitamento = Mathf.Max(0.15f, Vector3.Dot(direcao, vento));
                total += direcao * b.velocidadeVela * aproveitamento;
            }
            ImpulsoVelas = Vector3.ClampMagnitude(total, b.velocidadeVela * 1.5f);
        }

        // ---------- Consultas ----------

        public bool Ocupada(Vector2Int celula) => dados.Contem(celula.x, celula.y);

        public bool TemVizinha(Vector2Int celula)
        {
            return Ocupada(celula + Vector2Int.up) || Ocupada(celula + Vector2Int.down)
                || Ocupada(celula + Vector2Int.left) || Ocupada(celula + Vector2Int.right);
        }

        public int QuantidadeVizinhas(Vector2Int celula)
        {
            int total = 0;
            for (int lado = 0; lado < 4; lado++)
            {
                if (Ocupada(celula + Direcao(lado))) total++;
            }
            return total;
        }

        public bool PodeColocarFundacao(Vector2Int celula) => !Ocupada(celula) && TemVizinha(celula);

        private static GameObject[] flutuadores;
        private readonly List<Vector2Int> candidatasFlutuador = new List<Vector2Int>();
        private readonly HashSet<Vector2Int> celulasFlutuador = new HashSet<Vector2Int>();
        private static GameObject[] modelosFundacao;

        /// <summary>
        /// P3-03: uma das 4 fundações modeladas no Blender (Resources/Modelos/Jangada/Fundacao_*),
        /// sorteada pela célula (sempre a mesma). Sem elas, o prefab antigo.
        /// </summary>
        private GameObject EscolherFundacao(Vector2Int celula)
        {
            if (modelosFundacao == null)
            {
                var lista = new System.Collections.Generic.List<GameObject>();
                foreach (GameObject modelo in Resources.LoadAll<GameObject>("Modelos/Jangada"))
                    if (modelo.name.StartsWith("Fundacao_")) lista.Add(modelo);
                lista.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); // mesma ordem no editor e no celular
                modelosFundacao = lista.ToArray();
            }
            if (modelosFundacao.Length == 0) return prefabFundacao;
            uint sorteio = (uint)(celula.x * 92837111) ^ (uint)(celula.y * 689287499);
            return modelosFundacao[sorteio % (uint)modelosFundacao.Length];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparModelos()
        {
            modelosFundacao = null;
            flutuadores = null;
        }

        /// <summary>
        /// M1-10: alterna as células da borda como um tabuleiro e deixa o miolo livre.
        /// O teto também vale para jangadas irregulares, com buracos ou células isoladas.
        /// Só roda ao carregar, construir ou destruir, nunca no Update.
        /// </summary>
        private void AtualizarFlutuadores()
        {
            candidatasFlutuador.Clear();
            celulasFlutuador.Clear();
            foreach (Vector2Int celula in fundacoes.Keys)
            {
                if (((celula.x ^ celula.y) & 1) == 0 && BordaFlutuador(celula) != 0)
                    candidatasFlutuador.Add(celula);
            }

            // Ordem explícita: a ordem de construção e a ordem das células no save não interferem.
            candidatasFlutuador.Sort(CompararCelulasFlutuador);
            int quantidade = Mathf.Min(candidatasFlutuador.Count, fundacoes.Count / 2);
            for (int i = 0; i < quantidade; i++) celulasFlutuador.Add(candidatasFlutuador[i]);

            foreach (var entrada in fundacoes)
            {
                Transform fundacao = entrada.Value.transform;
                Transform existente = fundacao.Find("Flutuador");
                if (!celulasFlutuador.Contains(entrada.Key))
                {
                    if (existente == null) continue;
                    // Destroy é adiado: retirar da hierarquia antes de o combinador recolher as malhas.
                    existente.gameObject.SetActive(false);
                    existente.SetParent(null, false);
                    Destroy(existente.gameObject);
                }
                else
                {
                    PoseFlutuador(entrada.Key, out Vector2 deslocamento, out float angulo);
                    if (existente != null)
                    {
                        Vector3 posicao = existente.localPosition;
                        Quaternion rotacao = Quaternion.Euler(0f, angulo, 0f);
                        if (Mathf.Approximately(posicao.x, deslocamento.x) &&
                            Mathf.Approximately(posicao.z, deslocamento.y) && existente.localRotation == rotacao)
                            continue;
                        existente.localPosition = new Vector3(deslocamento.x, posicao.y, deslocamento.y);
                        existente.localRotation = rotacao;
                    }
                    else AdicionarFlutuador(fundacao, entrada.Key);
                }

                // Recolhe os filhos atuais e invalida os lotes antigos, inclusive ao remover um flutuador.
                GarantirCombinador().RegistrarPeca(entrada.Value, entrada.Key);
            }
        }

        private static int CompararCelulasFlutuador(Vector2Int a, Vector2Int b)
        {
            int ordem = a.x.CompareTo(b.x);
            return ordem != 0 ? ordem : a.y.CompareTo(b.y);
        }

        private int BordaFlutuador(Vector2Int celula)
        {
            int borda = 0;
            for (int lado = 0; lado < 4; lado++)
                if (!fundacoes.ContainsKey(celula + Direcao(lado))) borda |= 1 << lado;
            return borda;
        }

        private static uint HashFlutuador(Vector2Int celula) =>
            unchecked((uint)(celula.x * 73856093) ^ (uint)(celula.y * 19349663) ^ 0x9E3779B9u);

        private void PoseFlutuador(Vector2Int celula, out Vector2 deslocamento, out float angulo)
        {
            int borda = BordaFlutuador(celula);
            Vector2 direcao = Vector2.zero;
            int ladoPrincipal = -1;
            int inicio = (int)(HashFlutuador(celula) % 4u);
            for (int i = 0; i < 4; i++)
            {
                int lado = (inicio + i) % 4;
                if ((borda & (1 << lado)) == 0) continue;
                direcao += (Vector2)Direcao(lado);
                if (ladoPrincipal < 0) ladoPrincipal = lado;
            }
            // Deslocamento discreto em direção à borda/quina, mantendo o barril sob as tábuas.
            deslocamento = direcao * (tamanhoCelula * 0.12f);
            angulo = (ladoPrincipal & 1) == 0 ? 0f : 90f;
        }

        private void AdicionarFlutuador(Transform fundacao, Vector2Int celula)
        {
            if (flutuadores == null)
            {
                // Dois modelos e dois materiais compartilhados Jogo/Toon já existentes:
                // madeira curtida e plástico azul-acinzentado fosco, sem caixotes ou ferrugem.
                flutuadores = new[]
                {
                    Resources.Load<GameObject>("Modelos/Flutuadores/barril_deitado"),
                    Resources.Load<GameObject>("Modelos/Flutuadores/barril_azul")
                };
            }
            GameObject modelo = flutuadores[(HashFlutuador(celula) >> 8) & 1u];
            if (modelo == null) return;
            PoseFlutuador(celula, out Vector2 deslocamento, out float angulo);
            InstanciarFlutuador(fundacao, modelo, "Flutuador", deslocamento.x, deslocamento.y, angulo, 1f);
        }

        private static void InstanciarFlutuador(Transform fundacao, GameObject modelo, string nome,
            float dx, float dz, float anguloY, float escala)
        {
            GameObject flutuador = Instantiate(modelo, fundacao, false);
            flutuador.name = nome;
            flutuador.transform.localRotation = Quaternion.Euler(0f, anguloY, 0f);
            flutuador.transform.localScale = Vector3.one * escala;
            flutuador.transform.localPosition = Vector3.zero;
            // O topo do flutuador fica logo abaixo das tábuas, pelo tamanho real do modelo (já escalado),
            // medido no espaço da fundação (a jangada pode estar inclinada pela onda na hora de construir).
            float topo = float.MinValue;
            foreach (MeshFilter filtro in flutuador.GetComponentsInChildren<MeshFilter>())
            {
                if (filtro.sharedMesh == null) continue;
                Bounds b = filtro.sharedMesh.bounds;
                Matrix4x4 m = fundacao.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                float meio = m.MultiplyPoint3x4(b.center).y;
                float meiaAltura = Mathf.Abs(m.m10) * b.extents.x + Mathf.Abs(m.m11) * b.extents.y + Mathf.Abs(m.m12) * b.extents.z;
                topo = Mathf.Max(topo, meio + meiaAltura);
            }
            float y = topo > float.MinValue ? -0.16f - topo : -0.60f;
            flutuador.transform.localPosition = new Vector3(dx, y, dz);
        }

        public bool PodeColocarEstacao(Vector2Int celula) => Ocupada(celula) && dados.Estacao(celula.x, celula.y) == null;

        /// <summary>Centro de uma célula, em coordenadas locais da jangada.</summary>
        public Vector3 PosicaoLocal(Vector2Int celula)
        {
            return new Vector3((celula.x + 0.5f) * tamanhoCelula, 0f, (celula.y + 0.5f) * tamanhoCelula);
        }

        public Vector3 PosicaoMundo(Vector2Int celula) => transform.TransformPoint(PosicaoLocal(celula));

        public Vector2Int CelulaDaPosicaoLocal(Vector3 local)
        {
            return new Vector2Int(Mathf.FloorToInt(local.x / tamanhoCelula), Mathf.FloorToInt(local.z / tamanhoCelula));
        }

        /// <summary>Centro da jangada no mundo.</summary>
        public Vector3 CentroMundo => transform.TransformPoint(new Vector3(Limites.center.x, 0f, Limites.center.y));

        /// <summary>Lados: 0 = +Z, 1 = +X, 2 = -Z, 3 = -X.</summary>
        public static Vector2Int Direcao(int lado)
        {
            switch (lado)
            {
                case 0: return Vector2Int.up;
                case 1: return Vector2Int.right;
                case 2: return Vector2Int.down;
                default: return Vector2Int.left;
            }
        }

        /// <summary>Ponto (no mundo) onde a rede de coleta recolhe o entulho.</summary>
        public Vector3 PontoDaRede(DadosEstacao rede)
        {
            Vector3 local = PosicaoLocal(new Vector2Int(rede.x, rede.z))
                + Quaternion.Euler(0f, rede.angulo, 0f) * Vector3.forward * (tamanhoCelula * 0.5f + 0.5f);
            return transform.TransformPoint(local);
        }

        // ---------- Paredes ----------

        /// <summary>Converte a borda para a forma guardada (só lados 0 e 1).</summary>
        private static void Canonica(ref Vector2Int celula, ref int lado)
        {
            if (lado == 2)
            {
                celula += Vector2Int.down;
                lado = 0;
            }
            else if (lado == 3)
            {
                celula += Vector2Int.left;
                lado = 1;
            }
        }

        public bool TemParede(Vector2Int celula, int lado)
        {
            Canonica(ref celula, ref lado);
            return dados.PecaNaBorda(celula.x, 0, celula.y, lado) != null;
        }

        /// <summary>Há parede entre duas células vizinhas?</summary>
        public bool ParedeEntre(Vector2Int de, Vector2Int para)
        {
            Vector2Int diferenca = para - de;
            for (int lado = 0; lado < 4; lado++)
            {
                if (Direcao(lado) == diferenca) return TemParede(de, lado);
            }
            return false;
        }

        public bool PodeColocarParede(Vector2Int celula, int lado)
        {
            if (TemParede(celula, lado)) return false;
            return Ocupada(celula) || Ocupada(celula + Direcao(lado));
        }

        public bool AdicionarParede(Vector2Int celula, int lado)
        {
            if (!PodeColocarParede(celula, lado)) return false;
            Canonica(ref celula, ref lado);
            var nova = new PecaConstruida(TiposPeca.MeiaParede, celula.x, 0, celula.y, lado) { id = dados.NovoId() };
            dados.pecas.Add(nova);
            CriarParede(nova);
            Partida.Instancia?.Eventos.AvisarConstruiu("parede");
            Mudou?.Invoke();
            return true;
        }

        // ---------- Mudanças ----------

        public bool AdicionarFundacao(Vector2Int celula)
        {
            if (Ocupada(celula)) return false;
            var nova = new CelulaJangada(celula.x, celula.y, TipoFundacao);
            dados.celulas.Add(nova);
            CriarFundacao(nova);
            AtualizarFlutuadores();
            Partida.Instancia?.Eventos.AvisarConstruiu(TipoFundacao);
            AtualizarLimites();
            Mudou?.Invoke();
            return true;
        }

        public bool AdicionarEstacao(Vector2Int celula, string tipo, float angulo = 0f)
        {
            if (!PodeColocarEstacao(celula)) return false;
            if ((tipo == "ancora" || tipo == "canhao") && !PodeColocarAncora(celula, ((Mathf.RoundToInt(angulo / 90f) % 4) + 4) % 4)) return false;
            var nova = new DadosEstacao(celula.x, celula.y, tipo) { angulo = angulo };
            dados.estacoes.Add(nova);
            CriarEstacao(nova);
            Partida.Instancia?.Eventos.AvisarConstruiu(tipo);
            Mudou?.Invoke();
            return true;
        }

        public void DanificarFundacao(Vector2Int celula, float dano) =>
            DanificarFundacao(celula, new Dano(dano, TipoDano.Mordida, Faccao.Fauna, "tubarao", PosicaoMundo(celula)));

        public void DanificarFundacao(Vector2Int celula, in Dano dano)
        {
            VidaDaFundacao(celula)?.Receber(dano, Time.timeAsDouble);
        }

        public void RemoverFundacao(Vector2Int celula)
        {
            var removida = dados.Celula(celula.x, celula.y);
            if (removida == null) return;
            dados.celulas.Remove(removida);
            vidasFundacoes.Remove(celula);
            Partida.Instancia?.Eventos.AvisarPecaDestruida(TipoFundacao);
            if (fundacoes.TryGetValue(celula, out GameObject fundacao))
            {
                combinador?.RemoverPeca(fundacao);
                Destroy(fundacao);
                fundacoes.Remove(celula);
            }

            DadosEstacao estacao = dados.Estacao(celula.x, celula.y);
            if (estacao != null)
            {
                dados.estacoes.Remove(estacao);
                if (estacao.tipo == "ancora" && !TemAncora) Partida.Instancia?.Ancorar(false);
                Partida.Instancia?.Eventos.AvisarPecaDestruida(estacao.tipo);
                if (estacoes.TryGetValue(celula, out GameObject objeto))
                {
                    Destroy(objeto);
                    estacoes.Remove(celula);
                }
                Partida.Instancia?.Avisar(Textos.F("aviso.perdeu_estacao", BancoItens.Nome(estacao.tipo)));
            }

            // Paredes que ficaram soltas (sem fundação dos dois lados) caem junto.
            for (int i = dados.pecas.Count - 1; i >= 0; i--)
            {
                PecaConstruida parede = dados.pecas[i];
                if (parede.andar != 0 || !TiposPeca.EhBorda(parede.tipo)) continue;
                var a = new Vector2Int(parede.x, parede.z);
                if (Ocupada(a) || Ocupada(a + Direcao(parede.lado))) continue;
                dados.pecas.RemoveAt(i);
                Partida.Instancia?.Eventos.AvisarPecaDestruida("parede");
                if (objetosPecas.TryGetValue(parede.id, out GameObject objetoParede))
                {
                    combinador?.RemoverPeca(objetoParede);
                    Destroy(objetoParede);
                    objetosPecas.Remove(parede.id);
                }
            }

            AtualizarFlutuadores();
            AtualizarLimites();
            Mudou?.Invoke();
        }

        // ---------- Interação (botão Usar) ----------

        private float vidaRotulo = -1f;
        private int custoRotulo, versaoRotulo = -1;
        private string rotuloConserto;

        /// <summary>Texto do botão Usar ao mirar nesta peça, ou null se não há o que fazer.</summary>
        public string RotuloInteracao(Vector2Int celula, bool ehEstacao) => RotuloInteracao(celula, ehEstacao, new ContextoInteracao(Partida.Instancia, null));

        public string RotuloInteracao(Vector2Int celula, bool ehEstacao, in ContextoInteracao contexto)
        {
            if (!ehEstacao)
            {
                CelulaJangada dadosCelula = dados.Celula(celula.x, celula.y);
                if (dadosCelula == null || dadosCelula.vida >= Balanceamento.Atual.vidaMaximaFundacao) return null;
                int custo = Balanceamento.Atual.consertoTabuas;
                if (vidaRotulo != dadosCelula.vida || custoRotulo != custo || versaoRotulo != Textos.Versao)
                {
                    vidaRotulo = dadosCelula.vida;
                    custoRotulo = custo;
                    versaoRotulo = Textos.Versao;
                    rotuloConserto = Textos.F("construcao.consertar", vidaRotulo, custo);
                }
                return rotuloConserto;
            }

            DadosEstacao estacao = dados.Estacao(celula.x, celula.y);
            return estacao == null ? null : Estacoes.Rotulo(estacao, contexto.capacidades);
        }

        public void Interagir(Vector2Int celula, bool ehEstacao) => Interagir(celula, ehEstacao,
            new ContextoInteracao(Partida.Instancia, null, rumo: Partida.Instancia.Jogador != null ? Partida.Instancia.Jogador.Yaw : 0f));

        public ResultadoInteracao Interagir(Vector2Int celula, bool ehEstacao, in ContextoInteracao contexto)
        {
            var partida = contexto.capacidades;
            if (partida == null) return ResultadoInteracao.Indisponivel;

            if (!ehEstacao)
            {
                CelulaJangada dadosCelula = dados.Celula(celula.x, celula.y);
                if (dadosCelula == null || dadosCelula.vida >= Balanceamento.Atual.vidaMaximaFundacao) return ResultadoInteracao.Indisponivel;
                int custo = Balanceamento.Atual.consertoTabuas;
                if (!partida.Inventario.Remover("tabua", custo))
                {
                    partida.Avisar(Textos.F("aviso.precisa_tabuas", custo));
                    return ResultadoInteracao.FaltamRecursos;
                }
                VidaDaFundacao(celula).Curar(Balanceamento.Atual.vidaMaximaFundacao);
                NotificarVisualFundacaoMudou(celula);
                partida.Avisar(Textos.T("aviso.fundacao_consertada"));
                return ResultadoInteracao.Concluida;
            }

            DadosEstacao estacao = dados.Estacao(celula.x, celula.y);
            return estacao != null ? Estacoes.Interagir(this, estacao, contexto) : ResultadoInteracao.Indisponivel;
        }

        // ---------- Peças na cena ----------

        private void CriarJangadaInicial()
        {
            // 2x2 centrada na origem da jangada: células -1 e 0 nos dois eixos.
            for (int x = -1; x <= 0; x++)
            {
                for (int z = -1; z <= 0; z++)
                {
                    dados.celulas.Add(new CelulaJangada(x, z, TipoFundacao));
                }
            }
        }

        private void ReconstruirPecas()
        {
            GarantirCombinador().LimparTudo();
            foreach (GameObject peca in fundacoes.Values) if (peca != null) Destroy(peca);
            foreach (GameObject peca in estacoes.Values) if (peca != null) Destroy(peca);
            foreach (GameObject peca in objetosPecas.Values) if (peca != null) Destroy(peca);
            fundacoes.Clear();
            vidasFundacoes.Clear();
            estacoes.Clear();
            objetosPecas.Clear();

            foreach (CelulaJangada celula in dados.celulas)
            {
                if (celula.vida <= 0f) celula.vida = 100f; // save antigo sem esse campo
                CriarFundacao(celula);
            }
            AtualizarFlutuadores();
            foreach (DadosEstacao estacao in dados.estacoes)
            {
                if (estacao.guardado == null) estacao.guardado = new List<PilhaItem>();
                CriarEstacao(estacao);
            }
            foreach (PecaConstruida peca in dados.pecas)
                if (peca.andar == 0 && TiposPeca.EhBorda(peca.tipo)) CriarParede(peca);
            AtualizarLimites();
        }

        private void CriarFundacao(CelulaJangada celula)
        {
            if (prefabFundacao == null)
            {
                Debug.LogError("Jangada: falta escolher o prefab da fundação no Inspector.", this);
                return;
            }

            var posicao = new Vector2Int(celula.x, celula.z);
            GameObject peca = Instantiate(EscolherFundacao(posicao), transform);
            peca.name = $"Fundacao ({celula.x}, {celula.z})";
            peca.transform.localPosition = PosicaoLocal(posicao);
            peca.transform.localRotation = Quaternion.identity;
            peca.AddComponent<PecaJangada>().Configurar(this, posicao, false);
            peca.AddComponent<Vida>().Configurar(VidaDaFundacao(posicao));
            fundacoes[posicao] = peca;
            GarantirCombinador().RegistrarPeca(peca, posicao);
        }

        private void CriarEstacao(DadosEstacao estacao)
        {
            var posicao = new Vector2Int(estacao.x, estacao.z);
            GameObject objeto = FabricaVisual.CriarEstacao(estacao.tipo, transform);
            objeto.transform.localPosition = PosicaoLocal(posicao);
            // A rede aponta para fora da jangada; as outras estações ficam alinhadas à grade.
            objeto.transform.localRotation = (estacao.tipo == "rede" || estacao.tipo == "ancora" || estacao.tipo == "canhao") ? Quaternion.Euler(0f, estacao.angulo, 0f) : Quaternion.identity;
            objeto.AddComponent<PecaJangada>().Configurar(this, posicao, true);
            objeto.AddComponent<EstacaoVisual>().Configurar(estacao, this);
            estacoes[posicao] = objeto;
        }

        private void CriarParede(PecaConstruida parede)
        {
            GameObject objeto = FabricaVisual.CriarParede(transform, tamanhoCelula);
            Vector3 local = PosicaoLocal(new Vector2Int(parede.x, parede.z));
            local += parede.lado == 0 ? new Vector3(0f, 0f, tamanhoCelula * 0.5f) : new Vector3(tamanhoCelula * 0.5f, 0f, 0f);
            objeto.transform.localPosition = local;
            objeto.transform.localRotation = parede.lado == 0 ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            objetosPecas[parede.id] = objeto;
            GarantirCombinador().RegistrarPeca(objeto, new Vector2Int(parede.x, parede.z));
        }

        private void AtualizarLimites()
        {
            if (dados.celulas.Count == 0)
            {
                float meio = tamanhoCelula * 0.5f;
                Limites = Rect.MinMaxRect(-meio, -meio, meio, meio);
                return;
            }

            int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
            foreach (CelulaJangada c in dados.celulas)
            {
                minX = Mathf.Min(minX, c.x);
                minZ = Mathf.Min(minZ, c.z);
                maxX = Mathf.Max(maxX, c.x);
                maxZ = Mathf.Max(maxZ, c.z);
            }

            Limites = Rect.MinMaxRect(
                minX * tamanhoCelula, minZ * tamanhoCelula,
                (maxX + 1) * tamanhoCelula, (maxZ + 1) * tamanhoCelula);
        }
    }
}
