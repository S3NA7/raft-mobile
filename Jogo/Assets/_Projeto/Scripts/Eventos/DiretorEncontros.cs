using System.Collections.Generic;
using Jogo.Core;
using Jogo.Inimigos.Piratas;
using Jogo.Mundo;
using Jogo.Progressao;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Diretor dos encontros (E7 aviões + E9 navios piratas, GDD 11, 12 e 20):
    /// - Agenda aviões pela conta pura (<see cref="LogicaDiretorEncontros"/>), NUNCA durante combate pirata;
    /// - Agenda navios piratas pela conta pura (<see cref="LogicaDiretorPiratas"/>): nível 6+, máx. 1 navio,
    ///   intervalo de 15 a 25 min, surgindo a ~200 m na neblina (lado oposto ao vento / à frente da jangada);
    /// - Registra avião, drop e navio na bússola; salva e restaura drop e navio ativos no save v3.
    /// </summary>
    public class DiretorEncontros : MonoBehaviour
    {
        public static DiretorEncontros Instancia { get; private set; }

        private const float Intervalo = 1f;
        private float relogio;
        private Aviao aviao;
        private SupplyDrop drop;
        private NavioPirata navio;
        private AlvoEncontro alvoAviao, alvoDrop, alvoNavio;
        private readonly List<PilhaItem> lootTemp = new List<PilhaItem>(6);
        private bool dropSalvoFalhou;
        private bool navioSalvoFalhou;
        private static readonly GameObject[] prefabsAviao = new GameObject[4];
        private static GameObject prefabDrop;
        private static readonly GameObject[] prefabsNavio = new GameObject[4];
        private readonly PoolObjetos poolCeu = new PoolObjetos("Pool encontros do céu", 4, 1);
        private static readonly string[] chavesAviao = { "", "aviao_1", "aviao_2", "aviao_3" };
        private const string ChaveDrop = "supply_drop";

        public NavioPirata NavioAtivo => navio;

        /// <summary>Final (E12): durante a passagem especial e o resgate, nada de aviões e piratas comuns.</summary>
        public bool BloqueadoPeloFinal { get; set; }

        public bool CombatePirataAtivo =>
            LogicaDiretorPiratas.EmCombatePirata(navio != null && !navio.Encerrado,
                navio != null ? navio.EstadoAtual : EstadoNavio.Removido);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Instancia = null;
            prefabDrop = null;
            for (int i = 0; i < prefabsNavio.Length; i++) prefabsNavio[i] = null;
            for (int i = 0; i < prefabsAviao.Length; i++) prefabsAviao[i] = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegistrarCriacao()
        {
            // "Novo jogo" recarrega a cena: nasce de novo junto com a Partida (revisão do Antigravity).
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= AoCarregarCena;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += AoCarregarCena;
            CriarSePrecisar();
        }

        private static void AoCarregarCena(UnityEngine.SceneManagement.Scene cena, UnityEngine.SceneManagement.LoadSceneMode modo)
        {
            if (modo == UnityEngine.SceneManagement.LoadSceneMode.Single) CriarSePrecisar();
        }

        private static void CriarSePrecisar()
        {
            if (Instancia != null || Partida.Instancia == null) return;
            new GameObject("Diretor de encontros").AddComponent<DiretorEncontros>();
        }

        private void Awake()
        {
            if (Instancia != null && Instancia != this) { Destroy(this); return; }
            Instancia = this;
            alvoNavio = new AlvoEncontro(TipoAlvoBussola.Navio, 10);
            alvoDrop = new AlvoEncontro(TipoAlvoBussola.Drop, 20);
            alvoAviao = new AlvoEncontro(TipoAlvoBussola.Aviao, 30);
        }

        private void OnEnable()
        {
            Sinalizador.Disparou += AoDisparar;
            RegistroBussola.Registrar(alvoNavio);
            RegistroBussola.Registrar(alvoAviao);
            RegistroBussola.Registrar(alvoDrop);
        }

        private void OnDisable()
        {
            Sinalizador.Disparou -= AoDisparar;
            RegistroBussola.Remover(alvoNavio);
            RegistroBussola.Remover(alvoAviao);
            RegistroBussola.Remover(alvoDrop);
            if (aviao != null)
            {
                poolCeu.Devolver(chavesAviao[Mathf.Clamp(aviao.tier, 1, 3)], aviao.gameObject);
                aviao = null;
            }
            if (drop != null) poolCeu.Devolver(ChaveDrop, drop.gameObject);
        }

        private void OnDestroy()
        {
            if (partidaEscutada != null)
            {
                partidaEscutada.Eventos.JogadorDesmaiou -= AoVoltar;
                partidaEscutada.Eventos.JogadorRevivido -= AoVoltar;
            }
            if (Instancia == this) Instancia = null;
        }

        // M6-02: respiro depois de desmaiar/reviver (o navio não chega logo em seguida).
        private Partida partidaEscutada;
        private bool pertoDaIlha;

        private void AoVoltar()
        {
            Partida partida = Partida.Instancia;
            if (partida != null) partida.Estado.encontros.desdeRetorno = 0d;
        }

        private void Start()
        {
            // Drop e navio que estavam ativos quando o jogo foi salvo voltam no mesmo lugar.
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            partidaEscutada = partida;
            partida.Eventos.JogadorDesmaiou += AoVoltar;
            partida.Eventos.JogadorRevivido += AoVoltar;
            DadosEncontros e = partida.Estado.encontros;
            if (e.temDropAtivo && e.drop.lootRestante != null && e.drop.lootRestante.Count > 0)
            {
                CriarDrop(e.drop.tier, OrigemFlutuante.Origem.ParaUnity(e.drop.x, e.drop.z, 0f), e.drop.lootRestante, true, (float)e.drop.tempoRestante);
                dropSalvoFalhou = drop == null;
            }
            if (e.temNavioAtivo && e.navio != null)
            {
                bool jogadorNoNavio = partida.Estado.plataformaJogador == PlataformaNavio.Id;
                RestaurarNavio(e.navio, jogadorNoNavio, partida.Estado.posicaoJogadorLocal);
                navioSalvoFalhou = navio == null;
            }
        }

        private int TierAviaoLiberado()
        {
            SistemaProgressao p = SistemaProgressao.Instancia;
            if (p == null) return 0;
            if (p.EstaDesbloqueado(DesbloqueiosProgressao.AviaoTier3)) return 3;
            if (p.EstaDesbloqueado(DesbloqueiosProgressao.AviaoTier2)) return 2;
            return p.EstaDesbloqueado(DesbloqueiosProgressao.AviaoTier1) ? 1 : 0;
        }

        private bool PirataTier1Liberado(out int nivelAtual)
        {
            SistemaProgressao p = SistemaProgressao.Instancia;
            if (p == null) { nivelAtual = 1; return false; }
            nivelAtual = p.Nivel;
            return p.EstaDesbloqueado(DesbloqueiosProgressao.PiratasTier1);
        }

        private void Update()
        {
            relogio -= Time.deltaTime;
            if (relogio > 0f) return;
            float passou = Intervalo - relogio;
            relogio = Intervalo;
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null) return;
            DadosEncontros e = partida.Estado.encontros;

            if (aviao != null && (aviao.Terminou || !aviao.isActiveAndEnabled))
            {
                poolCeu.Devolver(chavesAviao[Mathf.Clamp(aviao.tier, 1, 3)], aviao.gameObject);
                aviao = null;
            }

            if (navio != null && navio.Encerrado) navio = null;

            bool combatePirata = CombatePirataAtivo;

            // M6-02: relógios das janelas de respiro (segundos de jogo; vão para o save).
            e.desdeRetorno += passou;
            e.desdeChegadaIlha += passou;
            e.desdeAviao += passou;
            e.desdeNavio += passou;
            bool perto = SistemaIlhas.PertoDaIlha(partida.Jangada.CentroMundo, 60f);
            if (perto && !pertoDaIlha) e.desdeChegadaIlha = 0d;
            pertoDaIlha = perto;
            Balanceamento b = Balanceamento.Atual;
            double respiroAviao = LogicaDiretorEncontros.RespiroRestante(double.PositiveInfinity, double.PositiveInfinity,
                e.desdeNavio, 0d, 0d, b.intervaloEntreEncontros);
            double respiroNavio = LogicaDiretorEncontros.RespiroRestante(e.desdeRetorno, e.desdeChegadaIlha,
                e.desdeAviao, b.respiroAposRetorno, b.respiroNaIlha, b.intervaloEntreEncontros);

            // Agenda dos aviões em CONTAGEM REGRESSIVA (save v3): -1 = não agendado; nunca durante combate pirata.
            int tierAviao = BloqueadoPeloFinal ? 0 : TierAviaoLiberado();
            if (tierAviao > 0 && aviao == null)
            {
                if (e.proximoAviaoEm < 0d) e.proximoAviaoEm = LogicaDiretorEncontros.PrimeiroAviaoApos;
                else
                {
                    e.proximoAviaoEm -= passou;
                    if (e.proximoAviaoEm <= 0d)
                    {
                        bool pode = LogicaDiretorEncontros.PodeLancarAviao(true, 0d, 0d, false, combatePirata, out double adiarAviao,
                                navioAtivo: navio != null, respiroRestante: respiroAviao);
                        if (pode && LancarAviao(partida, tierAviao))
                        {
                            e.proximoAviaoEm = LogicaDiretorEncontros.ProximoVoo(0d, Random.value);
                            e.desdeAviao = 0d;
                        }
                        else e.proximoAviaoEm = pode ? LogicaDiretorEncontros.AdiamentoSeOcupado : System.Math.Max(adiarAviao, LogicaDiretorEncontros.AdiamentoSeOcupado);
                    }
                }
            }

            // Agenda dos piratas em CONTAGEM REGRESSIVA (save v3): nível 6+, máx. 1 navio, 15–25 min.
            bool pirataLiberado = PirataTier1Liberado(out int nivelJogador) && !BloqueadoPeloFinal;
            if (pirataLiberado && navio == null)
            {
                if (e.proximoPirataEm < 0d) e.proximoPirataEm = LogicaDiretorPiratas.PrimeiroNavioApos;
                else
                {
                    e.proximoPirataEm -= passou;
                    if (e.proximoPirataEm <= 0d)
                    {
                        bool pode = LogicaDiretorPiratas.PodeLancarNavio(true, nivelJogador, 0d, 0d, false, out double adiarNavio,
                                aviaoAtivo: aviao != null, respiroRestante: respiroNavio);
                        if (pode && LancarNavio(partida, NavioPirataDefinicao.Tier1.distanciaAvistar))
                            e.proximoPirataEm = LogicaDiretorPiratas.ProximoNavio(0d, Random.value);
                        else e.proximoPirataEm = pode ? LogicaDiretorPiratas.AdiamentoSeOcupado : System.Math.Max(adiarNavio, LogicaDiretorPiratas.AdiamentoSeOcupado);
                    }
                }
            }

            // Drop e navio ativos vão para o save (posição absoluta e estado atual).
            if (drop != null || !dropSalvoFalhou) e.temDropAtivo = drop != null;
            if (drop != null) SalvarDrop(e);

            if (navio != null || !navioSalvoFalhou) e.temNavioAtivo = navio != null;
            if (navio != null) navio.PreencherSave(e.navio);

            alvoNavio.Atualizar(navio != null ? navio.transform : null);
            alvoAviao.Atualizar(aviao != null ? aviao.transform : null);
            alvoDrop.Atualizar(drop != null ? drop.transform : null);
        }

        private void SalvarDrop(DadosEncontros e)
        {
            OrigemFlutuante.Origem.ParaAbsoluta(drop.transform.position, out e.drop.x, out e.drop.z);
            e.drop.tier = drop.Tier;
            e.drop.tempoRestante = drop.TempoRestante;
            e.drop.lootRestante.Clear();
            for (int i = 0; i < drop.Loot.Count; i++) e.drop.lootRestante.Add(drop.Loot[i]);
        }

        /// <summary>Menu de depuração: lança um avião já (tier liberado, no mínimo 1), se não houver outro no céu.</summary>
        public void ForcarAviaoAgora()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null || aviao != null) return;
            LancarAviao(partida, Mathf.Max(1, TierAviaoLiberado()));
        }

        /// <summary>Menu de depuração (E9): faz surgir um navio pirata tier 1 a ~120 m, se não houver outro.</summary>
        public void ForcarNavioAgora() => ForcarNavioAgora(0);

        /// <summary>Depuração e final: navio do tier pedido (0 = sorteado pelo nível) a ~120 m.</summary>
        public void ForcarNavioAgora(int tier)
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null || navio != null) return;
            LancarNavio(partida, 120f, tier, obrigatorio: true);
        }

        /// <summary>Menu de depuração (E9): zera os pontos fracos do navio ativo para testar rendição/abordagem.</summary>
        public void RenderNavioAtivo()
        {
            if (navio != null && !navio.Encerrado) navio.ForcarRendicao();
        }

        /// <summary>Tier do próximo navio: com os piratas tier 2 liberados (nível 11), 60% de chance de vir o médio.</summary>
        private static int SortearTierNavio()
        {
            SistemaProgressao p = SistemaProgressao.Instancia;
            bool tier2 = p != null && p.EstaDesbloqueado(DesbloqueiosProgressao.PiratasTier2);
            return tier2 && Random.value < 0.6f ? 2 : 1;
        }

        private readonly ZonaIlha[] zonasIlha = new ZonaIlha[2];

        /// <summary>
        /// FIX-02: o navio entra pelo mar aberto, nunca de dentro de uma ilha nem com uma no meio do caminho. Com a
        /// jangada encostada numa ilha, o ataque é adiado (devolve false), menos quando o navio é
        /// <paramref name="obrigatorio"/> (final e depuração): ele entra pelo lado do mar.
        /// </summary>
        private bool LancarNavio(Partida partida, float distancia, int tier = 0, bool obrigatorio = false)
        {
            if (navio != null) return false;
            Vector3 centroJangada = partida.Jangada.CentroMundo;
            distancia = Mathf.Max(50f, distancia);

            // Surge do lado oposto ao vento / à frente da jangada, dentro da neblina (~200 m).
            Vector3 direcao = (partida.DirecaoMovimento - partida.Vento * 0.65f);
            direcao.y = 0f;
            if (direcao.sqrMagnitude < 0.04f) direcao = partida.DirecaoMovimento;
            direcao = direcao.sqrMagnitude > 0.01f ? direcao.normalized : Vector3.forward;

            // Pequena variação angular para não vir sempre da mesma linha reta.
            direcao = Quaternion.Euler(0f, Random.Range(-28f, 28f), 0f) * direcao;
            bool livre = RotaIlha.EscolherEntrada(new Vector2(centroJangada.x, centroJangada.z), new Vector2(direcao.x, direcao.z),
                distancia, zonasIlha, SistemaIlhas.ZonasNavegacao(zonasIlha), out Vector2 entrada);
            if (!livre && !obrigatorio) return false;
            return LancarNavioEm(partida, new Vector3(entrada.x, 0f, entrada.y), tier);
        }

        /// <summary>Prova do FIX-02: o navio surge num ponto escolhido, mesmo com uma ilha no meio do caminho.</summary>
        public bool ForcarNavioEm(Vector3 origem, int tier)
        {
            Partida partida = Partida.Instancia;
            return partida != null && partida.Jangada != null && LancarNavioEm(partida, origem, tier);
        }

        private bool LancarNavioEm(Partida partida, Vector3 origem, int tier)
        {
            if (navio != null) return false;
            if (tier <= 0) tier = SortearTierNavio();
            NavioPirata criado = InstanciarNavio(ref tier);
            if (criado == null) return false;

            NavioPirataDefinicao def = NavioPirataDefinicao.DoTier(tier);
            Vector3 paraJangada = partida.Jangada.CentroMundo - origem;
            float rumo = Mathf.Atan2(paraJangada.x, paraJangada.z) * Mathf.Rad2Deg;

            navio = criado;
            navio.EstadoMudou += AoMudarNavio;
            navio.Encerrou += AoEncerrarNavio;
            navio.IniciarNovo(origem, rumo, def);
            navioSalvoFalhou = false;
            alvoNavio.Atualizar(navio.transform);

            if (partida.Estado != null && partida.Estado.encontros != null)
            {
                partida.Estado.encontros.temNavioAtivo = true;
                partida.Estado.encontros.desdeNavio = 0d; // M6-02: conta para o respiro do avião
                navio.PreencherSave(partida.Estado.encontros.navio);
            }
            return true;
        }

        private void RestaurarNavio(DadosNavio dados, bool jogadorNoNavio, Vector3 localJogador)
        {
            if (navio != null) return;
            int tier = Mathf.Max(1, dados.tier);
            NavioPirata criado = InstanciarNavio(ref tier);
            if (criado == null) return;

            navio = criado;
            navio.EstadoMudou += AoMudarNavio;
            navio.Encerrou += AoEncerrarNavio;
            navio.RestaurarDoSave(dados, NavioPirataDefinicao.DoTier(tier), jogadorNoNavio, localJogador);
            navioSalvoFalhou = false;
            alvoNavio.Atualizar(navio != null && !navio.Encerrado ? navio.transform : null);
        }

        /// <summary>Prefab Resources/Piratas/NavioPirata_T{tier}; sem ele, cai para o tier 1 (e corrige o tier).</summary>
        private static NavioPirata InstanciarNavio(ref int tier)
        {
            tier = Mathf.Clamp(tier, 1, 3);
            if (prefabsNavio[tier] == null) prefabsNavio[tier] = Resources.Load<GameObject>("Piratas/NavioPirata_T" + tier);
            if (prefabsNavio[tier] == null && tier > 1)
            {
                Debug.LogWarning($"[DiretorEncontros] Falta Resources/Piratas/NavioPirata_T{tier}: vem o tier 1.");
                tier = 1;
                if (prefabsNavio[1] == null) prefabsNavio[1] = Resources.Load<GameObject>("Piratas/NavioPirata_T1");
            }
            GameObject prefab = prefabsNavio[tier];
            if (prefab == null)
            {
                Debug.LogError("[DiretorEncontros] Falta o prefab Resources/Piratas/NavioPirata_T1 (rode MontarNavio).");
                return null;
            }
            GameObject objeto = Instantiate(prefab);
            var componente = objeto.GetComponent<NavioPirata>();
            if (componente == null)
            {
                Debug.LogError("[DiretorEncontros] O prefab NavioPirata_T1 não tem o componente NavioPirata.");
                Destroy(objeto);
                return null;
            }
            return componente;
        }

        private void AoMudarNavio(NavioPirata alterado)
        {
            if (alterado != navio || Partida.Instancia == null) return;
            DadosEncontros e = Partida.Instancia.Estado.encontros;
            e.temNavioAtivo = !alterado.Encerrado;
            if (!alterado.Encerrado) alterado.PreencherSave(e.navio);
        }

        private void AoEncerrarNavio(NavioPirata terminado)
        {
            if (terminado != navio) return;
            navio.EstadoMudou -= AoMudarNavio;
            navio.Encerrou -= AoEncerrarNavio;
            navio = null;
            alvoNavio.Atualizar(null);
            if (Partida.Instancia != null)
            {
                DadosEncontros e = Partida.Instancia.Estado.encontros;
                e.temNavioAtivo = false;
                if (e.proximoPirataEm <= 0d)
                    e.proximoPirataEm = LogicaDiretorPiratas.ProximoNavio(0d, Random.value);
            }
        }

        private bool LancarAviao(Partida partida, int tier)
        {
            tier = Mathf.Clamp(tier, 1, 3);
            if (prefabsAviao[tier] == null) prefabsAviao[tier] = Resources.Load<GameObject>("Modelos/Ceu/Aviao_T" + tier);
            GameObject prefab = prefabsAviao[tier];
            if (prefab == null)
            {
                Debug.LogError("[DiretorEncontros] Falta o prefab Modelos/Ceu/Aviao_T" + tier + " (rode MontarEventosCeu).");
                return false;
            }
            Vector3 jangada = partida.Jangada.transform.position;
            float angulo = Random.Range(0f, 360f);
            Vector3 direcao = Quaternion.Euler(0f, angulo, 0f) * Vector3.forward;
            Vector3 lado = new Vector3(-direcao.z, 0f, direcao.x);
            Vector3 maisPerto = jangada + lado * Random.Range(-60f, 60f);
            float altura = tier == 1 ? 70f : tier == 2 ? 90f : 105f;
            GameObject objeto = poolCeu.TentarPegar(chavesAviao[tier]);
            if (objeto == null) objeto = Instantiate(prefab);
            aviao = objeto.GetComponent<Aviao>();
            if (aviao == null)
            {
                Debug.LogError("[DiretorEncontros] O prefab Aviao_T" + tier + " não tem o componente Aviao.");
                Destroy(objeto);
                return false;
            }
            aviao.tier = tier;
            poolCeu.Registrar(chavesAviao[tier], objeto);
            aviao.Iniciar(maisPerto, direcao, altura);
            return true;
        }

        private void AoDisparar(Vector3 origem, Vector3 direcao)
        {
            if (aviao == null || BloqueadoPeloFinal) return; // no final quem conta os sinais é o DiretorFinal
            float distancia = RegraSinalizador.DistanciaAteRota(new Vector2(origem.x, origem.z), aviao.RotaA, aviao.RotaB);
            float inclinacao = RegraSinalizador.Inclinacao(direcao);
            if (!RegraSinalizador.AviaoVe(aviao.NaJanela, distancia, inclinacao)) return;
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            if (drop != null)
            {
                partida.Avisar(Textos.T("aviso.caixa_no_mar")); // no máximo 1 drop (GDD 23)
                return;
            }
            if (!aviao.VerSinal()) return;
            Vector3 frente = partida.PosicaoIlhaAFrente() - partida.Jangada.transform.position;
            frente.y = 0f;
            frente = frente.sqrMagnitude > 0.01f ? frente.normalized : Vector3.forward;
            Vector3 ponto = partida.Jangada.transform.position + frente * Random.Range(30f, 60f) + Vector3.up * 60f;
            MontarLoot(aviao.tier, lootTemp);
            CriarDrop(aviao.tier, ponto, lootTemp, false, 480f);
            if (SistemaProgressao.Instancia != null)
                SistemaProgressao.Instancia.GanharXPPadrao(aviao.tier == 1 ? FontesXP.AviaoTier1 : aviao.tier == 2 ? FontesXP.AviaoTier2 : FontesXP.AviaoTier3);
        }

        /// <summary>Tabela de loot por tier (GDD 12.1). Só itens que já existem no jogo.</summary>
        private static void MontarLoot(int tier, List<PilhaItem> destino)
        {
            destino.Clear();
            destino.Add(new PilhaItem(tier >= 3 ? "carne_tubarao_assada" : "peixe_assado", 2));
            // Não existe água de qualidade superior: o T3 traz uma reserva maior de água potável.
            destino.Add(new PilhaItem("copo_agua", tier >= 3 ? 4 : 2));
            destino.Add(new PilhaItem(Partida.IdKitReviver, tier >= 3 ? 2 : 1));
            if (tier >= 2)
            {
                destino.Add(new PilhaItem(Sinalizador.IdCartucho, 1));
                destino.Add(new PilhaItem("peca_motor", 1));
            }
            if (tier >= 3) destino.Add(new PilhaItem("sucata_rara", 1));
        }

        private void CriarDrop(int tier, Vector3 posicao, IReadOnlyList<PilhaItem> itens, bool naAgua, float tempoRestante)
        {
            if (drop != null) return; // no máximo 1 drop (GDD 23)
            if (prefabDrop == null) prefabDrop = Resources.Load<GameObject>("Modelos/Ceu/SupplyDrop");
            if (prefabDrop == null)
            {
                Debug.LogError("[DiretorEncontros] Falta o prefab Modelos/Ceu/SupplyDrop (rode MontarEventosCeu).");
                return;
            }
            GameObject objeto = poolCeu.TentarPegar(ChaveDrop);
            if (objeto == null) objeto = Instantiate(prefabDrop);
            objeto.transform.SetPositionAndRotation(posicao, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            drop = objeto.GetComponent<SupplyDrop>();
            if (drop == null) { Destroy(objeto); return; }
            drop.VincularPool(poolCeu, ChaveDrop);
            drop.Configurar(tier, itens, naAgua, tempoRestante);
            drop.Terminou += AoTerminarDrop;
            dropSalvoFalhou = false;
            // Vai para o save na hora (um save no mesmo segundo não perde a caixa).
            if (Partida.Instancia != null)
            {
                Partida.Instancia.Estado.encontros.temDropAtivo = true;
                SalvarDrop(Partida.Instancia.Estado.encontros);
            }
        }

        private void AoTerminarDrop(SupplyDrop terminado)
        {
            if (terminado != drop) return;
            drop = null;
            if (Partida.Instancia != null) Partida.Instancia.Estado.encontros.temDropAtivo = false;
        }

        /// <summary>Alvo da bússola que segue um Transform (navio, avião ou drop).</summary>
        private sealed class AlvoEncontro : IAlvoBussola
        {
            private Transform alvo;
            public AlvoEncontro(TipoAlvoBussola tipo, int prioridade) { Tipo = tipo; Prioridade = prioridade; }
            public TipoAlvoBussola Tipo { get; }
            public int Prioridade { get; }
            public bool Ativo => alvo != null;
            public Vector3 PosicaoMundo => alvo != null ? alvo.position : Vector3.zero;
            public void Atualizar(Transform novo) => alvo = novo;
        }
    }
}
