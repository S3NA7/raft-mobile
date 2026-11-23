using System.Collections.Generic;
using Jogo.Core;
using Jogo.Mundo;
using Jogo.Progressao;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Diretor dos encontros (E7, GDD 12 e 20; piratas entram na E9). Agenda os aviões pela conta pura
    /// (LogicaDiretorEncontros), lança o avião do tier liberado cruzando perto da jangada, confere cada sinal
    /// pela RegraSinalizador e solta o drop à frente da jangada. Salva a contagem regressiva e o drop ativo
    /// em EstadoJogo.encontros (save v3). Criado sozinho com a Partida; sem desbloqueio, não faz nada.
    /// </summary>
    public class DiretorEncontros : MonoBehaviour
    {
        public static DiretorEncontros Instancia { get; private set; }

        private const float Intervalo = 1f;
        private float relogio;
        private Aviao aviao;
        private SupplyDrop drop;
        private AlvoEncontro alvoAviao, alvoDrop;
        private readonly List<PilhaItem> lootTemp = new List<PilhaItem>(6);
        private bool dropSalvoFalhou;
        private static readonly GameObject[] prefabsAviao = new GameObject[4];
        private static GameObject prefabDrop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Instancia = null;
            prefabDrop = null;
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
            alvoAviao = new AlvoEncontro(TipoAlvoBussola.Aviao, 30);
            alvoDrop = new AlvoEncontro(TipoAlvoBussola.Drop, 20);
        }

        private void OnEnable()
        {
            Sinalizador.Disparou += AoDisparar;
            RegistroBussola.Registrar(alvoAviao);
            RegistroBussola.Registrar(alvoDrop);
        }

        private void OnDisable()
        {
            Sinalizador.Disparou -= AoDisparar;
            RegistroBussola.Remover(alvoAviao);
            RegistroBussola.Remover(alvoDrop);
        }

        private void OnDestroy()
        {
            if (Instancia == this) Instancia = null;
        }

        private void Start()
        {
            // Drop que estava boiando quando o jogo foi salvo volta no mesmo lugar.
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            DadosEncontros e = partida.Estado.encontros;
            if (e.temDropAtivo && e.drop.lootRestante != null && e.drop.lootRestante.Count > 0)
            {
                CriarDrop(e.drop.tier, OrigemFlutuante.Origem.ParaUnity(e.drop.x, e.drop.z, 0f), e.drop.lootRestante, true, (float)e.drop.tempoRestante);
                dropSalvoFalhou = drop == null;
            }
        }

        private int TierLiberado()
        {
            SistemaProgressao p = SistemaProgressao.Instancia;
            if (p == null) return 0;
            if (p.EstaDesbloqueado(DesbloqueiosProgressao.AviaoTier3)) return 3;
            if (p.EstaDesbloqueado(DesbloqueiosProgressao.AviaoTier2)) return 2;
            return p.EstaDesbloqueado(DesbloqueiosProgressao.AviaoTier1) ? 1 : 0;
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

            if (aviao != null && aviao.Terminou)
            {
                Destroy(aviao.gameObject);
                aviao = null;
            }

            // Agenda em CONTAGEM REGRESSIVA (save v3): -1 = não agendado; só conta sem avião no céu.
            int tier = TierLiberado();
            if (tier > 0 && aviao == null)
            {
                if (e.proximoAviaoEm < 0d) e.proximoAviaoEm = LogicaDiretorEncontros.PrimeiroAviaoApos;
                else
                {
                    e.proximoAviaoEm -= passou;
                    if (e.proximoAviaoEm <= 0d)
                    {
                        const bool combatePirata = false; // entra na E9
                        if (LogicaDiretorEncontros.PodeLancarAviao(true, 0d, 0d, false, combatePirata, out double adiar)
                            && LancarAviao(partida, tier))
                            e.proximoAviaoEm = LogicaDiretorEncontros.ProximoVoo(0d, Random.value);
                        else e.proximoAviaoEm = LogicaDiretorEncontros.AdiamentoSeOcupado;
                    }
                }
            }

            // Drop ativo vai para o save (posição absoluta e o que falta).
            if (drop != null || !dropSalvoFalhou) e.temDropAtivo = drop != null;
            if (drop != null) SalvarDrop(e);
            alvoAviao.Atualizar(aviao != null ? aviao.transform : null);
            alvoDrop.Atualizar(drop != null ? drop.transform : null);
        }

        private void SalvarDrop(DadosEncontros e)
        {
            {
                OrigemFlutuante.Origem.ParaAbsoluta(drop.transform.position, out e.drop.x, out e.drop.z);
                e.drop.tier = drop.Tier;
                e.drop.tempoRestante = drop.TempoRestante;
                e.drop.lootRestante.Clear();
                for (int i = 0; i < drop.Loot.Count; i++) e.drop.lootRestante.Add(drop.Loot[i]);
            }
        }

        /// <summary>Menu de depuração: lança um avião já (tier liberado, no mínimo 1), se não houver outro no céu.</summary>
        public void ForcarAviaoAgora()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null || aviao != null) return;
            LancarAviao(partida, Mathf.Max(1, TierLiberado()));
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
            GameObject objeto = Instantiate(prefab);
            aviao = objeto.GetComponent<Aviao>();
            if (aviao == null)
            {
                Debug.LogError("[DiretorEncontros] O prefab Aviao_T" + tier + " não tem o componente Aviao.");
                Destroy(objeto);
                return false;
            }
            aviao.tier = tier;
            aviao.Iniciar(maisPerto, direcao, altura);
            return true;
        }

        private void AoDisparar(Vector3 origem, Vector3 direcao)
        {
            if (aviao == null) return;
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
            destino.Add(new PilhaItem("peixe_assado", 2));
            destino.Add(new PilhaItem("copo_agua", 2));
            destino.Add(new PilhaItem(Partida.IdKitReviver, tier >= 3 ? 2 : 1));
            if (tier >= 2)
            {
                destino.Add(new PilhaItem(Sinalizador.IdCartucho, 1));
                destino.Add(new PilhaItem("peca_motor", 1));
            }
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
            GameObject objeto = Instantiate(prefabDrop, posicao, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            drop = objeto.GetComponent<SupplyDrop>();
            if (drop == null) { Destroy(objeto); return; }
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

        /// <summary>Alvo da bússola que segue um Transform (avião ou drop).</summary>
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
