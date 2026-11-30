using System;
using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jogo.Mundo
{
    /// <summary>
    /// Ilhas temáticas (E4, GDD seções 7.1, 0.2 e 0.3). Quando o nível libera um bioma, a ilha dele surge à
    /// frente da rota (~350 m, posição absoluta salva em EstadoJogo.ilhas). Perto, a cena aditiva carrega de
    /// forma assíncrona, a raiz é posicionada pela origem flutuante e registrada nela, e os filhos ligam em
    /// lotes. Longe (e sem o jogador nela), descarrega. Se a jangada passar direto, a ilha volta para a frente
    /// (sem perder o progresso). Uma ilha temática carregada por vez. Sem biomas em Resources/Biomas,
    /// não faz nada (o jogo de hoje continua igual).
    /// Revisão do Antigravity: recriado a cada cena carregada; a ilha ativa não troca no meio de um
    /// carregamento nem com a ilha carregada; não carrega duas vezes; cena com defeito não entra em laço.
    /// </summary>
    public class SistemaIlhas : MonoBehaviour
    {
        public static SistemaIlhas Instancia { get; private set; }

        /// <summary>Nível do jogador (ligado ao SistemaProgressao pelas LigacoesProgressao). Padrão: 1.</summary>
        public static Func<int> LerNivel = () => 1;

        /// <summary>O jogador pisou numa ilha temática pela primeira vez (id do bioma).</summary>
        public static event Action<string> IlhaDescoberta;

        [SerializeField] private float distanciaSurgir = 350f;
        [SerializeField] private float distanciaCarregar = 350f;
        [SerializeField] private float distanciaDescarregar = 420f;
        [SerializeField] private float distanciaReposicionar = 600f;
        private const float Intervalo = 0.5f;

        private readonly List<BiomaDefinicao> biomas = new List<BiomaDefinicao>();
        private readonly List<GameObject> raizesCena = new List<GameObject>(8);
        private readonly HashSet<string> cenasComDefeito = new HashSet<string>();
        private float relogio;
        private DadosIlhaTematica ativa;
        private BiomaDefinicao biomaAtivo;
        private RaizIlha raizCarregada;
        private string cenaCarregada;
        private bool carregando;
        private AsyncOperation descarregando;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Instancia = null;
            IlhaDescoberta = null;
            LerNivel = () => 1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Registrar()
        {
            SceneManager.sceneLoaded -= AoCarregarCena;
            SceneManager.sceneLoaded += AoCarregarCena;
            CriarSePrecisar();
        }

        // "Novo jogo" recarrega a cena: o sistema precisa nascer de novo junto com a Partida.
        private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
        {
            if (modo == LoadSceneMode.Single) CriarSePrecisar();
        }

        private static void CriarSePrecisar()
        {
            if (Instancia != null || Partida.Instancia == null) return;
            if (Resources.LoadAll<BiomaDefinicao>("Biomas").Length == 0) return; // ainda sem ilhas temáticas
            new GameObject("Sistema de ilhas").AddComponent<SistemaIlhas>();
        }

        private void Awake()
        {
            if (Instancia != null && Instancia != this) { Destroy(this); return; }
            Instancia = this;
            biomas.AddRange(Resources.LoadAll<BiomaDefinicao>("Biomas"));
            biomas.Sort((a, b) => a.nivelMinimo.CompareTo(b.nivelMinimo));
        }

        private void OnDestroy()
        {
            if (Instancia != this) return;
            if (raizCarregada != null) OrigemFlutuante.RemoverRaiz(raizCarregada.transform);
            // Destruído no meio (troca de cena): não deixa a cena aditiva órfã.
            if (!string.IsNullOrEmpty(cenaCarregada) && SceneManager.GetSceneByName(cenaCarregada).isLoaded)
                SceneManager.UnloadSceneAsync(cenaCarregada);
            Instancia = null;
        }

        /// <summary>
        /// Menu de depuração: revela a próxima ilha temática (mesmo sem o nível) e a põe a ~140 m à frente,
        /// para testar carregar, a mistura de ambiente, o calor e os puzzles sem jogar horas.
        /// </summary>
        public void TrazerParaPerto()
        {
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null || biomas.Count == 0) return;
            Func<int> antes = LerNivel;
            LerNivel = () => 99;
            RevelarLiberadas(partida);
            LerNivel = antes;
            if (ativa == null) return;
            float distancia = distanciaSurgir;
            distanciaSurgir = 140f;
            PorAFrente(partida, ativa);
            distanciaSurgir = distancia;
            relogio = 0f;
        }

        /// <summary>
        /// Depuração e fotógrafo: traz para perto uma ilha ESPECÍFICA (ex.: "caverna"), mesmo com outra ainda não
        /// visitada na frente da fila. Só funciona sem ilha carregada (nunca troca com o jogador em cima).
        /// </summary>
        private bool ativaForcada;

        public bool TrazerParaPerto(string biomaId)
        {
            if (string.IsNullOrEmpty(biomaId)) { TrazerParaPerto(); return ativa != null; }
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null || carregando || raizCarregada != null) return false;
            BiomaDefinicao bioma = BuscarBioma(biomaId);
            if (bioma == null) return false;
            // Só a ilha pedida entra no estado (as outras continuam presas ao nível).
            DadosIlhaTematica dados = Buscar(partida.Estado.ilhas, biomaId);
            if (dados == null)
            {
                dados = new DadosIlhaTematica { id = bioma.id, bioma = bioma.id };
                partida.Estado.ilhas.Add(dados);
            }
            ativaForcada = true; // não troca de ilha até esta carregar e descarregar, mesmo se já foi visitada
            ativa = dados;
            biomaAtivo = bioma;
            float distancia = distanciaSurgir;
            distanciaSurgir = 140f;
            PorAFrente(partida, ativa);
            distanciaSurgir = distancia;
            relogio = 0f;
            return true;
        }

        /// <summary>A ilha carregada terminou de ligar todos os lotes (RaizIlha.Pronta).</summary>
        public static bool IlhaPronta => Instancia != null && Instancia.raizCarregada != null && Instancia.raizCarregada.Pronta;

        /// <summary>Id do bioma da ilha temática carregada agora (null se nenhuma).</summary>
        public static string BiomaCarregadoId
        {
            get
            {
                SistemaIlhas s = Instancia;
                return s != null && s.raizCarregada != null && s.biomaAtivo != null ? s.biomaAtivo.id : null;
            }
        }

        /// <summary>Ilha temática carregada agora (centro Unity e raio da praia), para a água rasa do mar.</summary>
        public static bool IlhaCarregada(out Vector3 centro, out float raioPraia)
        {
            centro = default;
            raioPraia = 0f;
            SistemaIlhas s = Instancia;
            if (s == null || s.raizCarregada == null || s.biomaAtivo == null) return false;
            centro = s.raizCarregada.transform.position;
            raioPraia = s.biomaAtivo.raioPraia;
            return true;
        }

        // FIX-02: raio real da costa por bioma, lido uma vez (a máscara da costa é um asset em Resources).
        private static readonly Dictionary<string, float> raiosCosta = new Dictionary<string, float>();

        private static float RaioCosta(string id, float reserva)
        {
            if (raiosCosta.TryGetValue(id, out float raio)) return raio;
            MascaraCosta mascara = MascaraCosta.Carregar(id);
            raio = mascara != null && mascara.raioCosta > 0f ? mascara.raioCosta : reserva;
            raiosCosta[id] = raio;
            return raio;
        }

        /// <summary>
        /// FIX-02: ilhas que os navios contornam (posições do Unity): a temática ativa, mesmo antes de a cena carregar,
        /// e a ilha comum. O vetor precisa ter pelo menos 2 posições. Devolve quantas preencheu. Sem lixo.
        /// </summary>
        public static int ZonasNavegacao(ZonaIlha[] destino)
        {
            int quantidade = 0;
            SistemaIlhas s = Instancia;
            if (s != null && s.ativa != null && s.biomaAtivo != null)
            {
                Vector3 centro = OrigemFlutuante.Origem.ParaUnity(s.ativa.x, s.ativa.z, 0f);
                destino[quantidade++] = new ZonaIlha(new Vector2(centro.x, centro.z), RaioCosta(s.biomaAtivo.id, s.biomaAtivo.raioPraia + 12f));
            }
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado != null && partida.Estado.ilhaPosicionada)
            {
                Vector3 comum = partida.Estado.posicaoIlha;
                destino[quantidade++] = new ZonaIlha(new Vector2(comum.x, comum.z), RaioCosta("comum", 20f));
            }
            return quantidade;
        }

        /// <summary>
        /// Mistura de ambiente do bioma carregado para o CicloDia: 1 perto da praia, 0 a 120 m dela,
        /// vezes a força do bioma. False se não há ilha temática carregada ou o bioma não pede.
        /// </summary>
        public static bool MisturaAmbiente(Vector3 referencia, out Color neblina, out float fator)
        {
            neblina = default;
            fator = 0f;
            SistemaIlhas s = Instancia;
            if (s == null || s.raizCarregada == null || s.biomaAtivo == null || !s.biomaAtivo.sobrescreverAmbiente) return false;
            Vector3 centro = s.raizCarregada.transform.position;
            float distancia = new Vector2(referencia.x - centro.x, referencia.z - centro.z).magnitude - s.biomaAtivo.raioPraia;
            // M1-03: curva suave nas duas pontas (sem "degrau" ao entrar e ao chegar na praia).
            float perto = 1f - Mathf.InverseLerp(20f, 140f, distancia);
            fator = perto * perto * (3f - 2f * perto) * s.biomaAtivo.forcaAmbiente;
            neblina = s.biomaAtivo.corNeblina;
            return fator > 0.001f;
        }

        /// <summary>M6-02: a jangada está na área da ilha temática carregada (praia + margem, em metros)?</summary>
        public static bool PertoDaIlha(Vector3 referencia, float margem)
        {
            SistemaIlhas s = Instancia;
            if (s == null || s.raizCarregada == null || s.biomaAtivo == null) return false;
            Vector3 centro = s.raizCarregada.transform.position;
            float distancia = new Vector2(referencia.x - centro.x, referencia.z - centro.z).magnitude;
            return distancia <= s.biomaAtivo.raioPraia + margem;
        }

        /// <summary>Alvo para a bússola: a ilha temática revelada e ainda não visitada (posição Unity).</summary>
        public bool TemAlvo(out Vector3 posicao, out string idBioma)
        {
            posicao = default;
            idBioma = null;
            if (ativa == null || (ativa.visitada && !revisitando)) return false;
            posicao = OrigemFlutuante.Origem.ParaUnity(ativa.x, ativa.z, 0f);
            idBioma = ativa.bioma;
            return true;
        }

        private void Update()
        {
            if (raizCarregada != null && !raizCarregada.Pronta) raizCarregada.AtivarProximoLote();

            relogio -= Time.deltaTime;
            if (relogio > 0f) return;
            relogio = Intervalo;
            Partida partida = Partida.Instancia;
            if (partida == null || partida.Jangada == null || partida.Estado == null) return;
            if (descarregando != null && !descarregando.isDone) return; // espera a cena anterior sair de vez
            descarregando = null;

            RevelarLiberadas(partida);
            if (ativa == null || biomaAtivo == null || carregando) return;

            OrigemFlutuante.Origem.ParaAbsoluta(partida.Jangada.transform.position, out double jx, out double jz);
            double distancia = LogicaIlhas.Distancia(jx, jz, ativa.x, ativa.z);
            bool jogadorNela = false;
            if (partida.Jogador != null)
            {
                OrigemFlutuante.Origem.ParaAbsoluta(partida.Jogador.transform.position, out double px, out double pz);
                double distJogador = LogicaIlhas.Distancia(px, pz, ativa.x, ativa.z);
                jogadorNela = distJogador <= biomaAtivo.raioPraia + 10f;
                if (distJogador <= biomaAtivo.raioPraia)
                {
                    revisitando = false; // chegou: daqui em diante ela fica onde está
                    if (!ativa.visitada)
                    {
                        ativa.visitada = true;
                        IlhaDescoberta?.Invoke(ativa.bioma);
                    }
                }
            }

            switch (LogicaIlhas.Decidir(distancia, raizCarregada != null, jogadorNela, ativa.visitada && !revisitando,
                         distanciaCarregar, distanciaDescarregar, distanciaReposicionar))
            {
                case AcaoIlha.Carregar: StartCoroutine(Carregar(ativa, biomaAtivo)); break;
                case AcaoIlha.Descarregar: Descarregar(); break;
                case AcaoIlha.Reposicionar: PorAFrente(partida, ativa); break;
            }
        }

        /// <summary>Cria (uma vez) os dados das ilhas que o nível já liberou e escolhe a ativa.</summary>
        private void RevelarLiberadas(Partida partida)
        {
            int nivel = LerNivel != null ? LerNivel() : 1;
            List<DadosIlhaTematica> ilhas = partida.Estado.ilhas;
            for (int i = 0; i < biomas.Count; i++)
            {
                BiomaDefinicao bioma = biomas[i];
                if (bioma.nivelMinimo > nivel || string.IsNullOrEmpty(bioma.nomeCena)) continue;
                if (Buscar(ilhas, bioma.id) != null) continue;
                var nova = new DadosIlhaTematica { id = bioma.id, bioma = bioma.id };
                PorAFrente(partida, nova);
                ilhas.Add(nova);
            }

            // Nunca troca a ativa no meio de um carregamento ou com a ilha carregada (o jogador pode estar
            // nela): a troca só acontece depois que a atual descarregar por distância.
            if (carregando || raizCarregada != null) return;
            if (ativaForcada) return; // depuração/fotógrafo pediu esta ilha: espera ela carregar
            if (ativa != null && !ativa.visitada) return;

            // 1º: a primeira ainda não visitada (na ordem do nível); 2º: uma já visitada que esteja perto
            // (save recarregado em cima da ilha, ou voltando a ela).
            DadosIlhaTematica escolhida = null;
            for (int i = 0; i < biomas.Count && escolhida == null; i++)
            {
                DadosIlhaTematica d = Buscar(ilhas, biomas[i].id);
                if (d != null && !d.visitada) escolhida = d;
            }
            if (escolhida == null)
            {
                OrigemFlutuante.Origem.ParaAbsoluta(partida.Jangada.transform.position, out double jx, out double jz);
                double melhor = distanciaCarregar;
                for (int i = 0; i < ilhas.Count; i++)
                {
                    double d = LogicaIlhas.Distancia(jx, jz, ilhas[i].x, ilhas[i].z);
                    if (d <= melhor && BuscarBioma(ilhas[i].bioma) != null) { melhor = d; escolhida = ilhas[i]; }
                }
            }
            bool revisita = false;
            if (escolhida == null)
            {
                escolhida = EscolherRevisita(partida, ilhas);
                revisita = escolhida != null;
            }
            if (escolhida == null || (escolhida == ativa && !revisita)) return;
            ativa = escolhida;
            biomaAtivo = BuscarBioma(escolhida.bioma);
            revisitando = revisita;
        }

        // FIX-03: a ilha ativa já foi visitada e está sendo trazida de novo para a frente da jangada.
        private bool revisitando;
        private bool[] visitadasTemp = System.Array.Empty<bool>(), pendentesTemp = System.Array.Empty<bool>();

        /// <summary>A ilha já visitada que volta, ou null se a jangada ainda está perto da última.</summary>
        private DadosIlhaTematica EscolherRevisita(Partida partida, List<DadosIlhaTematica> ilhas)
        {
            int ultima = -1;
            if (ativa != null)
            {
                OrigemFlutuante.Origem.ParaAbsoluta(partida.Jangada.transform.position, out double jx, out double jz);
                if (LogicaIlhas.Distancia(jx, jz, ativa.x, ativa.z) <= distanciaReposicionar) return null;
            }
            if (visitadasTemp.Length < biomas.Count)
            {
                visitadasTemp = new bool[biomas.Count];
                pendentesTemp = new bool[biomas.Count];
            }
            for (int i = 0; i < biomas.Count; i++)
            {
                DadosIlhaTematica dados = Buscar(ilhas, biomas[i].id);
                visitadasTemp[i] = dados != null && dados.visitada;
                pendentesTemp[i] = visitadasTemp[i] && TemPuzzlePendente(dados, biomas[i]);
                if (ativa != null && dados == ativa) ultima = i;
            }
            int escolhida = LogicaIlhas.ProximaARevisitar(visitadasTemp, pendentesTemp, biomas.Count, ultima);
            return escolhida >= 0 ? Buscar(ilhas, biomas[escolhida].id) : null;
        }

        private static bool TemPuzzlePendente(DadosIlhaTematica dados, BiomaDefinicao bioma)
        {
            for (int i = 0; i < bioma.puzzles.Length; i++)
                if (!dados.puzzlesResolvidos.Contains(bioma.puzzles[i])) return true;
            return false;
        }

        private void PorAFrente(Partida partida, DadosIlhaTematica dados)
        {
            Vector3 jangada = partida.Jangada.transform.position;
            Vector3 paraFrente = partida.PosicaoIlhaAFrente() - jangada;
            paraFrente.y = 0f;
            float rumo = paraFrente.sqrMagnitude > 0.01f ? Mathf.Atan2(paraFrente.x, paraFrente.z) * Mathf.Rad2Deg : 0f;
            OrigemFlutuante.Origem.ParaAbsoluta(jangada, out double jx, out double jz);
            LogicaIlhas.PosicaoAFrente(jx, jz, rumo, distanciaSurgir, out dados.x, out dados.z);
            if (raizCarregada != null && dados == ativa)
                raizCarregada.transform.position = OrigemFlutuante.Origem.ParaUnity(dados.x, dados.z, 0f);
        }

        private System.Collections.IEnumerator Carregar(DadosIlhaTematica dados, BiomaDefinicao bioma)
        {
            string nomeCena = bioma.nomeCena;
            if (cenasComDefeito.Contains(nomeCena) || SceneManager.GetSceneByName(nomeCena).isLoaded) yield break;
            carregando = true;
            ativaForcada = false; // a ilha pedida começou a carregar: daqui em diante vale a regra normal
            AsyncOperation operacao = SceneManager.LoadSceneAsync(nomeCena, LoadSceneMode.Additive);
            if (operacao == null)
            {
                Debug.LogWarning($"[SistemaIlhas] A cena {nomeCena} não está no build.");
                cenasComDefeito.Add(nomeCena);
                carregando = false;
                yield break;
            }
            while (!operacao.isDone) yield return null;

            Scene cena = SceneManager.GetSceneByName(nomeCena);
            raizesCena.Clear();
            if (cena.IsValid()) cena.GetRootGameObjects(raizesCena);
            RaizIlha raiz = null;
            for (int i = 0; i < raizesCena.Count && raiz == null; i++) raiz = raizesCena[i].GetComponent<RaizIlha>();
            // Sem RaizIlha, ou a ilha ativa mudou durante o carregamento: descarrega e não insiste.
            if (raiz == null || dados != ativa || bioma != biomaAtivo)
            {
                if (raiz == null)
                {
                    Debug.LogWarning($"[SistemaIlhas] A cena {nomeCena} não tem RaizIlha na raiz: não vou carregar de novo.");
                    cenasComDefeito.Add(nomeCena);
                }
                descarregando = SceneManager.UnloadSceneAsync(nomeCena);
                carregando = false;
                yield break;
            }
            raiz.transform.position = OrigemFlutuante.Origem.ParaUnity(dados.x, dados.z, 0f);
            OrigemFlutuante.RegistrarRaiz(raiz.transform);
            raiz.ComecarAtivacao();
            raizCarregada = raiz;
            cenaCarregada = nomeCena;
            carregando = false;
        }

        private void Descarregar()
        {
            if (raizCarregada == null) return;
            OrigemFlutuante.RemoverRaiz(raizCarregada.transform);
            raizCarregada = null;
            // Sem UnloadUnusedAssets no meio do jogo (GDD 0.2). Guarda a operação: nada carrega até ela acabar.
            if (!string.IsNullOrEmpty(cenaCarregada) && SceneManager.GetSceneByName(cenaCarregada).isLoaded)
                descarregando = SceneManager.UnloadSceneAsync(cenaCarregada);
            cenaCarregada = null;
        }

        private static DadosIlhaTematica Buscar(List<DadosIlhaTematica> ilhas, string id)
        {
            for (int i = 0; i < ilhas.Count; i++) if (ilhas[i].id == id) return ilhas[i];
            return null;
        }

        private BiomaDefinicao BuscarBioma(string id)
        {
            for (int i = 0; i < biomas.Count; i++) if (biomas[i].id == id) return biomas[i];
            return null;
        }
    }
}
