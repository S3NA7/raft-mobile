using System;
using Jogo.Core;
using Jogo.Construcao;
using Jogo.Mundo;
using Jogo.Progressao;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Final do jogo (E12, GDD seção 14), com a lógica pura em <see cref="LogicaFinal"/>:
    /// 1. o Farol de Resgate (estação "farol") ligado à noite chama o avião tier 3 numa passagem especial;
    /// 2. ele CIRCULA a jangada e o jogador precisa acertar 3 sinalizadores enquanto um navio pirata ataca;
    /// 3. o avião balança as asas e um bote de resgate vem até a jangada;
    /// 4. modo livre: aviões e piratas continuam (EstadoJogo.final.concluido).
    /// Errou a passagem: o avião vai embora e volta depois, com o farol ainda ligado.
    /// </summary>
    public class DiretorFinal : MonoBehaviour
    {
        public const string TipoEstacaoFarol = "farol";
        private const float Intervalo = 0.25f;
        private const float RaioCirculo = 140f;
        private const float AlturaCirculo = 105f;
        private const float DuracaoPassagem = 120f;
        private const float DistanciaBote = 120f;
        private const float VelocidadeBote = 4f;

        public static DiretorFinal Instancia { get; private set; }

        /// <summary>Uma vez, ao concluir o resgate (a HUD abre a tela final).</summary>
        public static event Action Resgatado;
        public EtapaFinal Etapa => etapa;
        public int SinaisVistos => sinais;

        private EtapaFinal etapa = EtapaFinal.Inativo;
        private float tempoNaEtapa;
        private float relogio;
        private int sinais;
        private Aviao aviao;
        private Transform bote;
        private GameObject prefabAviao, prefabBote;
        private ConfigFinal config = ConfigFinal.Padrao;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reiniciar()
        {
            Instancia = null;
            Resgatado = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AoAbrir()
        {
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
            new GameObject("Diretor do final").AddComponent<DiretorFinal>();
        }

        private void Awake()
        {
            if (Instancia != null && Instancia != this) { Destroy(this); return; }
            Instancia = this;
        }

        private void Start()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            DadosFinal f = partida.Estado.final;
            // A passagem e o resgate não são retomados do save: voltam a "farol ligado" e o avião vem de novo.
            if (f.concluido) etapa = EtapaFinal.Concluido;
            else if (Enum.TryParse(f.etapa, out EtapaFinal salva) && salva != EtapaFinal.Inativo) etapa = EtapaFinal.FarolLigado;
            Sinalizador.Disparou += AoDisparar;
        }

        private void OnDestroy()
        {
            Sinalizador.Disparou -= AoDisparar;
            if (Instancia == this) Instancia = null;
            if (DiretorEncontros.Instancia != null) DiretorEncontros.Instancia.BloqueadoPeloFinal = false;
        }

        /// <summary>Provas: põe a noite e encurta a espera do avião, SEM forçar o farol (vale a estação de verdade).</summary>
        public void DepuracaoNoite()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            partida.Estado.horaDoDia = 0.9f;
            tempoNaEtapa = Mathf.Max(tempoNaEtapa, config.esperaAteAviao);
        }

        /// <summary>Depuração: liga um farol "de mentira" (sem a estação) e já põe a noite.</summary>
        public void DepuracaoLigarFarol()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            partida.Estado.final.farolForcado = true;
            partida.Estado.horaDoDia = 0.9f;
            tempoNaEtapa = Mathf.Max(tempoNaEtapa, config.esperaAteAviao);
        }

        private static readonly string[] NomesEtapa = System.Enum.GetNames(typeof(EtapaFinal));

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null) return;
            float dt = Time.deltaTime;
            tempoNaEtapa += dt;
            AtualizarAviaoEBote(partida, dt);

            relogio -= dt;
            if (relogio > 0f) return;
            relogio = Intervalo;

            var s = new SituacaoFinal
            {
                temFarol = TemFarol(partida, out bool ligado),
                farolLigado = ligado,
                noite = LogicaFinal.EhNoite(partida.Estado.horaDoDia),
                sinaisVistos = sinais,
                aviaoSaiu = etapa == EtapaFinal.Passagem && (aviao == null || aviao.Terminou),
                boteChegou = bote != null && DistanciaPlano(bote.position, partida.Jangada.CentroMundo) <= 7f,
            };
            EtapaFinal proxima = LogicaFinal.Proxima(etapa, s, tempoNaEtapa, config);
            if (proxima != etapa) Trocar(partida, proxima);

            if (DiretorEncontros.Instancia != null)
                DiretorEncontros.Instancia.BloqueadoPeloFinal = LogicaFinal.BloqueiaEncontrosComuns(etapa);
            partida.Estado.final.etapa = NomesEtapa[(int)etapa]; // sem ToString: zero lixo por quadro
        }

        private void Trocar(Partida partida, EtapaFinal nova)
        {
            EtapaFinal anterior = etapa;
            etapa = nova;
            tempoNaEtapa = 0f;
            switch (nova)
            {
                case EtapaFinal.FarolLigado:
                    if (anterior == EtapaFinal.Passagem)
                    {
                        if (aviao != null) aviao.IrEmbora();
                        partida.Avisar(Textos.T("final.tente_de_novo"));
                    }
                    else partida.Avisar(Textos.T("final.farol_ligado"));
                    break;

                case EtapaFinal.Passagem:
                    sinais = 0;
                    LancarAviaoCirculando(partida);
                    // Prova final: um navio pirata ataca durante a passagem (tier 2 quando existir; hoje o tier 1).
                    if (DiretorEncontros.Instancia != null)
                    {
                        DiretorEncontros.Instancia.BloqueadoPeloFinal = true;
                        DiretorEncontros.Instancia.ForcarNavioAgora(2); // tier 2 (GDD 14.4; o tier 3 foi adiado)
                    }
                    partida.Avisar(Textos.T("final.aviao_chegando"));
                    break;

                case EtapaFinal.Resgate:
                    partida.Avisar(Textos.T("final.resgate_vindo"));
                    CriarBote(partida);
                    break;

                case EtapaFinal.Concluido:
                    partida.Estado.final.concluido = true;
                    if (aviao != null) aviao.IrEmbora();
                    if (SistemaProgressao.Instancia != null) SistemaProgressao.Instancia.GanharXP("final", 500, "final/resgate");
                    partida.Avisar(Textos.T("final.resgatado"));
                    partida.Salvar();
                    Resgatado?.Invoke();
                    break;
            }
        }

        private void AoDisparar(Vector3 origem, Vector3 direcao)
        {
            if (etapa != EtapaFinal.Passagem || aviao == null || aviao.Terminou) return;
            if (RegraSinalizador.Inclinacao(direcao) < 35f) return; // tem de ser para cima, como na regra normal
            if (DistanciaPlano(origem, aviao.transform.position) > RaioCirculo + 160f) return;
            sinais++;
            aviao.BalancarAsas();
            Partida.Instancia?.Avisar(Textos.F("final.sinais", sinais, config.sinaisNecessarios));
        }

        private void LancarAviaoCirculando(Partida partida)
        {
            // O avião da passagem anterior que ainda está indo embora sai de cena: a nova passagem tem o seu
            // (achado pela ProvaFinal: o 3º sinal caía no avião velho já longe e não contava).
            if (aviao != null && !aviao.Circulando) { Destroy(aviao.gameObject); aviao = null; }
            if (aviao != null) return;
            if (prefabAviao == null) prefabAviao = Resources.Load<GameObject>("Modelos/Ceu/Aviao_T3");
            if (prefabAviao == null) { Debug.LogError("[DiretorFinal] Falta Modelos/Ceu/Aviao_T3 (rode MontarEventosCeu)."); return; }
            GameObject objeto = Instantiate(prefabAviao);
            aviao = objeto.GetComponent<Aviao>();
            if (aviao == null) { Destroy(objeto); return; }
            aviao.tier = 3;
            aviao.IniciarCirculo(partida.Jangada.CentroMundo, RaioCirculo, AlturaCirculo, DuracaoPassagem);
        }

        private void CriarBote(Partida partida)
        {
            if (bote != null) return;
            if (prefabBote == null) prefabBote = Resources.Load<GameObject>("Modelos/Vulcao/BoteResgate");
            if (prefabBote == null) return; // sem o modelo ainda: o resgate termina pelo tempo (LogicaFinal)
            Vector3 centro = partida.Jangada.CentroMundo;
            Vector3 de = aviao != null ? aviao.transform.position - centro : Vector3.forward;
            de.y = 0f;
            de = de.sqrMagnitude > 0.01f ? de.normalized : Vector3.forward;
            Vector3 inicio = centro + de * DistanciaBote;
            if (Ondas.Instancia != null) inicio.y = Ondas.Instancia.AlturaEm(inicio);
            bote = Instantiate(prefabBote, inicio, Quaternion.LookRotation(-de)).transform;
            SinalizadorBote.Anexar(bote);
        }

        private void AtualizarAviaoEBote(Partida partida, float dt)
        {
            Vector3 centro = partida.Jangada.CentroMundo;
            if (aviao != null)
            {
                if (aviao.Circulando) aviao.AtualizarCentro(centro);
                else if (aviao.Terminou) { Destroy(aviao.gameObject); aviao = null; }
            }
            if (bote != null)
            {
                Vector3 para = centro - bote.position;
                para.y = 0f;
                float distancia = para.magnitude;
                if (distancia > 5f)
                {
                    Vector3 passo = para / distancia * Mathf.Min(VelocidadeBote * dt, distancia - 5f);
                    Vector3 p = bote.position + passo;
                    if (Ondas.Instancia != null) p.y = Ondas.Instancia.AlturaEm(p);
                    bote.SetPositionAndRotation(p, Quaternion.LookRotation(para, Vector3.up));
                }
                if (etapa == EtapaFinal.Concluido && tempoNaEtapa > 30f) { Destroy(bote.gameObject); bote = null; }
            }
        }

        private static bool TemFarol(Partida partida, out bool ligado)
        {
            ligado = false;
            if (partida.Estado.final.farolForcado) { ligado = true; return true; }
            var estacoes = partida.Jangada.Dados.estacoes;
            for (int i = 0; i < estacoes.Count; i++)
            {
                if (estacoes[i].tipo != TipoEstacaoFarol) continue;
                ligado = estacoes[i].ativa;
                return true;
            }
            return false;
        }

        private static float DistanciaPlano(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
