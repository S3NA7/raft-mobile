using Jogo.Combate;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Animação procedural da mão em primeira pessoa (P4-03): balanço ao andar/nadar,
    /// respiração parado, carga/arremesso/puxão do gancho e da vara, estocada da lança,
    /// gesto de comer/beber e troca de ferramenta.
    ///
    /// Tudo usa molas amortecidas em volta da pose de descanso guardada no Awake,
    /// sem Animator e sem lixo de memória por quadro.
    /// </summary>
    [DefaultExecutionOrder(58)] // depois de JogadorControle (50) e FerramentasJogador (55), antes de Gancho/Pesca (60)
    public class AnimacaoMao : MonoBehaviour
    {
        private const float VelocidadeAndarReferencia = 3.2f;
        private const float VelocidadeNadarReferencia = 2.2f;
        private const float DuracaoTroca = 0.25f;
        private const float DuracaoConsumir = 0.6f;
        private const float DuracaoGolpe = 0.12f;
        private const float IntervaloMinimoGolpe = 0.2f;
        private const float DuracaoArremesso = 0.16f;
        private const float AtrasoPuxaoAposArremesso = 0.22f;

        [Header("Referências (opcionais: busca no pai se vazio)")]
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private FerramentasJogador ferramentas;
        [SerializeField] private GanchoJogador gancho;
        [SerializeField] private PescaJogador pesca;
        [SerializeField] private ConstrutorJogador construtor;

        [Header("Configuração")]
        [Tooltip("Intensidade do balanço da mão ao andar ou nadar (0 desliga, 1 completo).")]
        [SerializeField, Range(0f, 1f)] private float balancoAoAndar = 1f;

        [Header("Molas")]
        [SerializeField, Min(1f)] private float frequenciaPosicao = 18f;
        [SerializeField, Range(0.4f, 1.2f)] private float amortecimentoPosicao = 0.72f;
        [SerializeField, Min(1f)] private float frequenciaRotacao = 16f;
        [SerializeField, Range(0.4f, 1.2f)] private float amortecimentoRotacao = 0.7f;

        // Pose base guardada no Awake
        private Vector3 posicaoDescanso;
        private Quaternion rotacaoDescanso;

        // Estado das molas (deslocamento relativo à pose de descanso)
        private Vector3 deslocamentoPosicao;
        private Vector3 velocidadePosicao;
        private Vector3 deslocamentoRotacao;
        private Vector3 velocidadeRotacao;

        // Movimento do jogador
        private Jangada jangada;
        private bool temPosicaoAnterior;
        private bool estavaNaJangada;
        private Vector3 ultimaPosicaoLocalJangada;
        private Vector3 ultimaPosicaoMundo;
        private float intensidadeMovimento;
        private float fatorNado;
        private float fasePasso;
        private float faseRespiracao;
        private Vector2 inerciaOlhar;

        // Estados das ações
        private string ferramentaAtual;
        private bool ganchoEstavaCarregando;
        private float ultimaForcaGancho;
        private bool pescaEstavaCarregando;
        private float ultimaForcaPesca;

        private float tempoArremesso;
        private float forcaArremesso;
        private float tempoDesdeArremesso = 10f;
        private float fasePuxao;

        private float tempoGolpe;
        private float recargaGolpe;
        private int ultimoQuadroGolpe = -1;

        private float tempoConsumir;
        private bool consumindoBebida;

        private float tempoTroca;

        // Só os modelos dos braços nadam: o pivô Mao e os encaixes das armas continuam os mesmos.
        private SensacaoCamera sensacaoCamera;
        private Transform bracoDireito;
        private Transform bracoEsquerdo;
        private Vector3 posicaoBracoDescanso;
        private Quaternion rotacaoBracoDescanso;
        private float pesoBracosNado;
        private float reservaFerramenta;

        /// <summary>Intensidade do balanço ao andar (0..1), pronta para a tela de configurações (P7-01).</summary>
        public float BalancoAoAndar
        {
            get => balancoAoAndar;
            set => balancoAoAndar = Mathf.Clamp01(value);
        }

        private void Awake()
        {
            posicaoDescanso = transform.localPosition;
            rotacaoDescanso = transform.localRotation;

            if (jogador == null) jogador = GetComponentInParent<JogadorControle>();
            if (ferramentas == null) ferramentas = GetComponentInParent<FerramentasJogador>();
            if (gancho == null) gancho = GetComponentInParent<GanchoJogador>();
            if (pesca == null) pesca = GetComponentInParent<PescaJogador>();
            if (construtor == null) construtor = GetComponentInParent<ConstrutorJogador>();

            OrigemFlutuante.Recentrou += AoRecentrar;
        }

        private void Start()
        {
            if (Partida.Instancia != null) jangada = Partida.Instancia.Jangada;
            if (ferramentas != null) ferramentaAtual = ferramentas.Selecionada;
            RegistrarPosicaoJogador();
            PrepararBracos();
        }

        private void PrepararBracos()
        {
            if (jogador != null) sensacaoCamera = jogador.GetComponent<SensacaoCamera>();
            bracoDireito = transform.Find("Braco");
            if (bracoDireito == null || sensacaoCamera == null) return;
            posicaoBracoDescanso = bracoDireito.localPosition;
            rotacaoBracoDescanso = bracoDireito.localRotation;
            // Uma única cópia na montagem, com malha/material compartilhados; sem criação durante o nado.
            bracoEsquerdo = Instantiate(bracoDireito.gameObject, transform, false).transform;
            bracoEsquerdo.name = "Braco esquerdo (nado)";
            Vector3 escala = bracoDireito.localScale;
            escala.x = -escala.x;
            bracoEsquerdo.localScale = escala;
            bracoEsquerdo.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            RestaurarBracos();
        }

        private void RestaurarBracos()
        {
            pesoBracosNado = 0f;
            if (bracoDireito != null)
                bracoDireito.SetLocalPositionAndRotation(posicaoBracoDescanso, rotacaoBracoDescanso);
            if (bracoEsquerdo != null) bracoEsquerdo.gameObject.SetActive(false);
            if (ferramentas != null) ferramentas.GuardarParaNadar(false);
        }

        private void OnDestroy()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            ultimaPosicaoMundo += deslocamento;
        }

        /// <summary>
        /// Dispara a estocada rápida da lança para frente (com retorno elástico pela mola).
        /// Protegido contra chamadas duplicadas no mesmo quadro.
        /// </summary>
        public void Golpear()
        {
            if (PausaJogo.Pausado || Time.timeScale <= 0f) return;
            PriorizarFerramenta();
            if (ultimoQuadroGolpe == Time.frameCount || recargaGolpe > 0f) return;
            ultimoQuadroGolpe = Time.frameCount;
            tempoGolpe = DuracaoGolpe;
            recargaGolpe = IntervaloMinimoGolpe;

            // Impulso imediato para frente e leve giro de pulso: dá peso ao golpe.
            velocidadePosicao += new Vector3(-0.35f, 0.2f, 3.6f);
            velocidadeRotacao += new Vector3(45f, -65f, 55f);
        }

        /// <summary>Recuo curto por tipo de arma, retornando pelas molas já existentes.</summary>
        public void Recuar(TipoArma tipo)
        {
            if (PausaJogo.Pausado || Time.timeScale <= 0f) return;
            PriorizarFerramenta();
            var config = ConfiguracaoCombate.Atual;
            if (config == null) return;
            RetornoArma retorno = config.Retorno(tipo);
            velocidadePosicao += retorno.impulsoMao;
            velocidadeRotacao += retorno.giroMao;
        }

        /// <summary>
        /// Leva a mão até perto da boca (centro-baixo da tela) e volta em ~0,6 s.
        /// </summary>
        public void Consumir(bool bebendo = false)
        {
            if (PausaJogo.Pausado || Time.timeScale <= 0f) return;
            PriorizarFerramenta();
            tempoConsumir = DuracaoConsumir;
            consumindoBebida = bebendo;
        }

        /// <summary>Dispara manualmente a animação de abaixar e subir a mão ao trocar de ferramenta.</summary>
        public void TrocarFerramenta()
        {
            if (PausaJogo.Pausado || Time.timeScale <= 0f) return;
            PriorizarFerramenta();
            tempoTroca = DuracaoTroca;
            velocidadePosicao.y -= 1.6f;
            velocidadeRotacao.x += 90f;
        }

        /// <summary>Pequeno tranco elástico quando um item puxado pelo gancho chega na mão (P7-02).</summary>
        public void ReceberItem()
        {
            if (PausaJogo.Pausado || Time.timeScale <= 0f) return;
            PriorizarFerramenta();
            velocidadePosicao += new Vector3(-0.08f, -0.45f, -0.22f);
            velocidadeRotacao += new Vector3(22f, -10f, 8f);
        }

        private void Update()
        {
            float dtReal = Time.deltaTime;
            if (dtReal <= 0f || PausaJogo.Pausado || Time.timeScale <= 0f) return;
            float dt = Mathf.Min(dtReal, 0.05f);

            if (jangada == null && Partida.Instancia != null) jangada = Partida.Instancia.Jangada;

            AtualizarMovimento(dt);
            AtualizarAcoes(dt);

            Vector3 alvoPosicao = Vector3.zero;
            Vector3 alvoRotacao = Vector3.zero;

            SomarRespiracaoEPasso(ref alvoPosicao, ref alvoRotacao);
            SomarInerciaOlhar(dt, ref alvoPosicao, ref alvoRotacao);
            SomarGanchoEVara(dt, ref alvoPosicao, ref alvoRotacao);
            SomarMiraArma(ref alvoPosicao, ref alvoRotacao);
            SomarGolpe(ref alvoPosicao, ref alvoRotacao);
            SomarConsumir(ref alvoPosicao, ref alvoRotacao);
            SomarTroca(ref alvoPosicao, ref alvoRotacao);

            AtualizarMola(ref deslocamentoPosicao, ref velocidadePosicao, alvoPosicao, frequenciaPosicao, amortecimentoPosicao, dt);
            AtualizarMola(ref deslocamentoRotacao, ref velocidadeRotacao, alvoRotacao, frequenciaRotacao, amortecimentoRotacao, dt);

            transform.localPosition = posicaoDescanso + deslocamentoPosicao;
            transform.localRotation = rotacaoDescanso * Quaternion.Euler(deslocamentoRotacao);
            AtualizarBracosNado(dt);
        }

        private void PriorizarFerramenta()
        {
            reservaFerramenta = 0.55f;
            RestaurarBracos();
        }

        private void AtualizarBracosNado(float dt)
        {
            if (bracoDireito == null || bracoEsquerdo == null || sensacaoCamera == null) return;
            bool acao = (!Entrada.AcaoBloqueada && (Entrada.AcaoPrincipalApertou
                || Entrada.AcaoPrincipalSegurando || Entrada.AcaoPrincipalSoltou || Entrada.Atacar || Entrada.Interagir))
                || tempoConsumir > 0f || tempoGolpe > 0f || tempoTroca > 0f || tempoArremesso > 0f
                || (gancho != null && (gancho.Carregando || gancho.Fora))
                || (pesca != null && (pesca.Carregando || pesca.Fora))
                || (ferramentas != null && ferramentas.Combate != null
                    && (ferramentas.Combate.Carga > 0f || ferramentas.Combate.Canhao != null))
                || (construtor != null && construtor.Ativo);
            if (acao)
            {
                // Antes de Gancho/Pesca/Arma: a ferramenta reaparece já no encaixe original neste quadro.
                PriorizarFerramenta();
                return;
            }
            reservaFerramenta = Mathf.Max(0f, reservaFerramenta - dt);
            bool nadando = jogador != null && jogador.isActiveAndEnabled && jogador.Nadando;
            float alvo = nadando && reservaFerramenta <= 0f ? 1f : 0f;
            pesoBracosNado = Mathf.MoveTowards(pesoBracosNado, alvo, dt * 4f);
            if (pesoBracosNado <= 0f)
            {
                RestaurarBracos();
                return;
            }
            if (ferramentas != null) ferramentas.GuardarParaNadar(true);
            if (!bracoEsquerdo.gameObject.activeSelf) bracoEsquerdo.gameObject.SetActive(true);
            AplicarBracada(bracoDireito, 1f, sensacaoCamera.FaseBracada);
            AplicarBracada(bracoEsquerdo, -1f, Mathf.Repeat(sensacaoCamera.FaseBracada + 0.5f, 1f));
        }

        private void AplicarBracada(Transform braco, float lado, float fase)
        {
            // A palma fica abaixo e ao lado da mira em toda a curva. Retorno mais aberto, sem cruzar o rosto.
            Vector3 recolhida = new Vector3(0.40f, -0.37f, 0.43f);
            Vector3 esticada = new Vector3(0.22f, -0.21f, 0.76f);
            Vector3 puxada = new Vector3(0.47f, -0.46f, 0.38f);
            Vector3 pos;
            Vector3 giro;
            float t;
            if (fase < 0.28f)
            {
                t = CurvaBracada(fase / 0.28f);
                pos = Vector3.LerpUnclamped(recolhida, esticada, t);
                giro = Vector3.LerpUnclamped(new Vector3(16f, -18f, 35f), new Vector3(4f, -8f, 78f), t);
            }
            else if (fase < 0.72f)
            {
                t = CurvaBracada((fase - 0.28f) / 0.44f);
                pos = Vector3.LerpUnclamped(esticada, puxada, t);
                giro = Vector3.LerpUnclamped(new Vector3(4f, -8f, 78f), new Vector3(32f, -25f, 100f), t);
            }
            else
            {
                t = CurvaBracada((fase - 0.72f) / 0.28f);
                pos = Vector3.LerpUnclamped(puxada, recolhida, t);
                pos.x += 0.06f * Mathf.Sin(t * Mathf.PI);
                giro = Vector3.LerpUnclamped(new Vector3(32f, -25f, 100f), new Vector3(16f, -18f, 35f), t);
            }
            float imersao = sensacaoCamera.ImersaoNado;
            pos.y -= imersao * (0.035f + SensacaoCamera.PulsoPuxada(fase) * 0.045f);
            giro.x += imersao * 12f;

            float flutuar = Mathf.Sin(sensacaoCamera.FaseFlutuacao + (lado < 0f ? 0.7f : 0f));
            Vector3 calma = new Vector3(0.33f + flutuar * 0.009f, -0.32f + flutuar * 0.012f, 0.57f);
            pos = Vector3.Lerp(calma, pos, sensacaoCamera.IntensidadeNado);
            giro = Vector3.Lerp(new Vector3(18f + flutuar * 3f, -12f, 62f + flutuar * 4f),
                giro, sensacaoCamera.IntensidadeNado);
            pos.x *= lado;
            giro.y *= lado;
            giro.z *= lado;

            // Espaço da câmera -> espaço do pivô original. Não desloca o ponto de saída de projéteis/cordas.
            Transform camera = transform.parent;
            Vector3 local = transform.InverseTransformPoint(camera.TransformPoint(pos));
            Quaternion rotacao = Quaternion.Inverse(transform.localRotation) * Quaternion.Euler(giro);
            Vector3 origem = lado > 0f ? posicaoBracoDescanso
                : transform.InverseTransformPoint(camera.TransformPoint(new Vector3(-0.48f, -0.70f, 0.42f)));
            Quaternion giroOrigem = lado > 0f ? rotacaoBracoDescanso : rotacao;
            braco.SetLocalPositionAndRotation(Vector3.Lerp(origem, local, pesoBracosNado),
                Quaternion.Slerp(giroOrigem, rotacao, pesoBracosNado));
        }

        private static float CurvaBracada(float t)
        {
            // Quintica: velocidade e aceleração zeram na entrada, na pega e no fim da puxada.
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        // ---------- Leitura do estado ----------

        private void RegistrarPosicaoJogador()
        {
            if (jogador == null) return;
            estavaNaJangada = jogador.NaJangada;
            ultimaPosicaoMundo = jogador.transform.position;
            if (jangada != null) ultimaPosicaoLocalJangada = jangada.transform.InverseTransformPoint(ultimaPosicaoMundo);
            temPosicaoAnterior = true;
        }

        private void AtualizarMovimento(float dt)
        {
            faseRespiracao += dt * 1.6f;

            float velocidadeHorizontal = 0f;
            bool nadando = false;

            if (jogador != null)
            {
                nadando = jogador.Nadando;
                bool naJangada = jogador.NaJangada;

                if (!temPosicaoAnterior || naJangada != estavaNaJangada)
                {
                    RegistrarPosicaoJogador();
                }
                else if (naJangada && jangada != null)
                {
                    Vector3 localAtual = jangada.transform.InverseTransformPoint(jogador.transform.position);
                    Vector3 delta = localAtual - ultimaPosicaoLocalJangada;
                    ultimaPosicaoLocalJangada = localAtual;
                    ultimaPosicaoMundo = jogador.transform.position;
                    delta.y = 0f;
                    if (delta.sqrMagnitude < 2.25f) velocidadeHorizontal = delta.magnitude / dt;
                }
                else
                {
                    Vector3 mundoAtual = jogador.transform.position;
                    Vector3 delta = mundoAtual - ultimaPosicaoMundo;
                    ultimaPosicaoMundo = mundoAtual;
                    delta.y = 0f;
                    if (delta.sqrMagnitude < 2.25f) velocidadeHorizontal = delta.magnitude / dt;
                }
            }

            float referencia = nadando ? VelocidadeNadarReferencia : VelocidadeAndarReferencia;
            float alvoIntensidade = Mathf.Clamp01(velocidadeHorizontal / referencia);
            if (alvoIntensidade < 0.05f) alvoIntensidade = 0f;

            intensidadeMovimento = Mathf.Lerp(intensidadeMovimento, alvoIntensidade, 1f - Mathf.Exp(-10f * dt));
            fatorNado = Mathf.Lerp(fatorNado, nadando ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));

            float frequenciaPasso = Mathf.Lerp(9.0f, 4.2f, fatorNado);
            if (intensidadeMovimento > 0.01f)
            {
                fasePasso += dt * frequenciaPasso * (0.45f + 0.55f * intensidadeMovimento);
                if (fasePasso > Mathf.PI * 200f) fasePasso -= Mathf.PI * 200f;
            }
        }

        private void AtualizarAcoes(float dt)
        {
            if (tempoArremesso > 0f) tempoArremesso = Mathf.Max(0f, tempoArremesso - dt);
            if (tempoGolpe > 0f) tempoGolpe = Mathf.Max(0f, tempoGolpe - dt);
            if (recargaGolpe > 0f) recargaGolpe = Mathf.Max(0f, recargaGolpe - dt);
            if (tempoConsumir > 0f) tempoConsumir = Mathf.Max(0f, tempoConsumir - dt);
            if (tempoTroca > 0f) tempoTroca = Mathf.Max(0f, tempoTroca - dt);
            tempoDesdeArremesso = Mathf.Min(10f, tempoDesdeArremesso + dt);

            // Troca de ferramenta (detectada automaticamente pelo FerramentasJogador).
            if (ferramentas != null)
            {
                string atual = ferramentas.Selecionada;
                if (ferramentaAtual != null && atual != ferramentaAtual)
                {
                    TrocarFerramenta();
                }
                ferramentaAtual = atual;
            }

            // Gancho: detecta transição Carregando -> Voando/Fora.
            if (gancho != null)
            {
                bool carregando = gancho.Carregando;
                if (carregando)
                {
                    ultimaForcaGancho = gancho.Forca;
                }
                else if (ganchoEstavaCarregando && gancho.Fora)
                {
                    DispararArremesso(ultimaForcaGancho, false);
                }
                ganchoEstavaCarregando = carregando;
            }

            // Vara de pesca: detecta transição Carregando -> Voando/Fora.
            if (pesca != null)
            {
                bool carregando = pesca.Carregando;
                if (carregando)
                {
                    ultimaForcaPesca = pesca.Forca;
                }
                else if (pescaEstavaCarregando && pesca.Fora)
                {
                    DispararArremesso(ultimaForcaPesca, true);
                }
                pescaEstavaCarregando = carregando;
            }

            // A Arma anima somente os golpes aceitos pela cadência.
        }

        private void DispararArremesso(float forca, bool ehVara)
        {
            forcaArremesso = 0.45f + 0.55f * Mathf.Clamp01(forca);
            tempoArremesso = DuracaoArremesso;
            tempoDesdeArremesso = 0f;
            fasePuxao = 0f;

            // Impulso elástico para frente: a mola arremessa e volta suavemente.
            float peso = forcaArremesso;
            velocidadePosicao += ehVara
                ? new Vector3(-0.15f, -0.35f, 1.4f) * peso
                : new Vector3(-0.25f, 0.25f, 2.6f) * peso;
            velocidadeRotacao += ehVara
                ? new Vector3(260f, -35f, 20f) * peso
                : new Vector3(175f, -55f, 45f) * peso;
        }

        // ---------- Camadas de movimento ----------

        private void SomarMiraArma(ref Vector3 pos, ref Vector3 rot)
        {
            if (ferramentas == null || ferramentas.Combate == null) return;
            float carga = ferramentas.Combate.Carga;
            pos += new Vector3(-0.045f, 0.025f, -0.06f) * carga;
            rot += new Vector3(5f, -12f, 4f) * carga;
        }

        private void SomarRespiracaoEPasso(ref Vector3 pos, ref Vector3 rot)
        {
            // Durante carga, golpe ou consumo, reduz o balanço de fundo para a ação ficar limpa.
            bool acaoForte = tempoConsumir > 0f || tempoGolpe > 0f
                || (gancho != null && gancho.Carregando)
                || (pesca != null && pesca.Carregando);
            float pesoFundo = acaoForte ? 0.3f : 1f;

            // Respiração leve quando parado (continua sutil mesmo andando).
            float pesoRespiracao = (1f - intensidadeMovimento * 0.65f) * pesoFundo;
            float resp = Mathf.Sin(faseRespiracao);
            pos.y += resp * 0.006f * pesoRespiracao;
            pos.z += Mathf.Cos(faseRespiracao) * 0.0025f * pesoRespiracao;
            rot.x += resp * 0.6f * pesoRespiracao;

            // Balanço ao andar/nadar em figura de 8 (cos em X, sin(2t) em Y).
            float balancoConfig = SensacaoCamera.BalancoAtivo ? balancoAoAndar : 0f;
            float pesoPasso = intensidadeMovimento * balancoConfig * pesoFundo * (1f - fatorNado);
            if (pesoPasso <= 0.001f) return;

            float ampX = Mathf.Lerp(0.022f, 0.032f, fatorNado);
            float ampY = Mathf.Lerp(0.015f, 0.022f, fatorNado);
            float ampRoll = Mathf.Lerp(2.2f, 4.5f, fatorNado);
            float ampPitch = Mathf.Lerp(1.2f, 2.5f, fatorNado);

            float ondaX = Mathf.Cos(fasePasso);
            float ondaY = Mathf.Sin(fasePasso * 2f);

            pos.x += ondaX * ampX * pesoPasso;
            pos.y += ondaY * ampY * pesoPasso;
            pos.z += Mathf.Sin(fasePasso) * 0.008f * fatorNado * pesoPasso;
            rot.x += ondaY * ampPitch * pesoPasso;
            rot.z -= ondaX * ampRoll * pesoPasso;
        }

        private void SomarInerciaOlhar(float dt, ref Vector3 pos, ref Vector3 rot)
        {
            Vector2 olhar = Entrada.Bloqueado ? Vector2.zero : Entrada.Olhar;
            Vector2 alvo = new Vector2(
                Mathf.Clamp(olhar.x * 0.12f, -1f, 1f),
                Mathf.Clamp(olhar.y * 0.12f, -1f, 1f));
            inerciaOlhar = Vector2.Lerp(inerciaOlhar, alvo, 1f - Mathf.Exp(-12f * dt));

            pos.x -= inerciaOlhar.x * 0.014f;
            pos.y -= inerciaOlhar.y * 0.01f;
            rot.y -= inerciaOlhar.x * 2.2f;
            rot.x += inerciaOlhar.y * 1.6f;
        }

        private void SomarGanchoEVara(float dt, ref Vector3 pos, ref Vector3 rot)
        {
            // Carregando gancho ou vara: recua para trás e para baixo proporcional à força.
            bool carregandoGancho = gancho != null && gancho.Carregando;
            bool carregandoPesca = pesca != null && pesca.Carregando;
            if (carregandoGancho || carregandoPesca)
            {
                float forcaBruta = carregandoGancho ? gancho.Forca : pesca.Forca;
                float f = Mathf.Pow(Mathf.Clamp01(forcaBruta), 0.85f);

                if (carregandoGancho)
                {
                    pos += new Vector3(0.04f, -0.1f, -0.18f) * f;
                    rot += new Vector3(-22f, 10f, -14f) * f;
                }
                else
                {
                    pos += new Vector3(0.03f, -0.06f, -0.14f) * f;
                    rot += new Vector3(-34f, 8f, -10f) * f;
                }

                // Tremor bem discreto perto da força máxima.
                if (forcaBruta > 0.85f)
                {
                    float tensao = (forcaBruta - 0.85f) / 0.15f;
                    pos.x += Mathf.Sin(Time.time * 42f) * 0.0025f * tensao;
                    pos.y += Mathf.Cos(Time.time * 47f) * 0.0025f * tensao;
                }
            }

            // Pulso de arremesso logo ao soltar (antes de voltar com mola).
            if (tempoArremesso > 0f)
            {
                float u = tempoArremesso / DuracaoArremesso;
                float peso = u * u * forcaArremesso;
                pos += new Vector3(-0.04f, -0.02f, 0.18f) * peso;
                rot += new Vector3(24f, -10f, 8f) * peso;
            }

            // Gancho fora e jogador segurando o botão: puxão ritmado recolhendo a corda.
            bool puxandoGancho = gancho != null && gancho.Fora
                && !Entrada.Bloqueado && Entrada.GanchoSegurando
                && tempoDesdeArremesso > AtrasoPuxaoAposArremesso;
            if (puxandoGancho)
            {
                fasePuxao += dt * 1.9f;
                float ciclo = Mathf.Repeat(fasePuxao, 1f);
                // Puxa rápido na primeira parte do ciclo (0..0.38) e relaxa para pegar mais corda (0.38..1).
                float tracao = ciclo < 0.38f
                    ? Mathf.Sin((ciclo / 0.38f) * Mathf.PI * 0.5f)
                    : Mathf.Cos(((ciclo - 0.38f) / 0.62f) * Mathf.PI * 0.5f);

                // Postura base segurando a corda + puxão ritmado.
                pos += new Vector3(-0.04f, -0.02f, -0.02f);
                pos += new Vector3(0.02f, -0.055f, -0.11f) * tracao;
                rot += new Vector3(-16f * tracao, -6f, -10f * tracao);
            }
            else if (gancho == null || !gancho.Fora)
            {
                fasePuxao = 0f;
            }

            // Peixe fisgado na vara: leve puxadinha ritmada chamando atenção.
            if (pesca != null && pesca.Fisgado)
            {
                float fisgada = Mathf.Sin(Time.time * 28f);
                pos.y += fisgada * 0.012f;
                rot.x += 10f + fisgada * 6f;
            }
        }

        private void SomarGolpe(ref Vector3 pos, ref Vector3 rot)
        {
            if (tempoGolpe <= 0f) return;
            float u = tempoGolpe / DuracaoGolpe;
            float curva = Mathf.Sin(u * Mathf.PI * 0.5f);
            pos += new Vector3(-0.08f, 0.03f, 0.32f) * curva;
            rot += new Vector3(6f, -12f, 10f) * curva;
        }

        private void SomarConsumir(ref Vector3 pos, ref Vector3 rot)
        {
            if (tempoConsumir <= 0f) return;

            float t = 1f - tempoConsumir / DuracaoConsumir; // 0 -> 1 em ~0,6 s
            // Sobe rápido (0..0.32), mantém perto da boca (0.32..0.72), volta suave (0.72..1).
            float peso;
            if (t < 0.32f) peso = Suave(t / 0.32f);
            else if (t < 0.72f) peso = 1f;
            else peso = 1f - Suave((t - 0.72f) / 0.28f);

            // Aproxima a mão do centro-baixo da tela ("boca") relativo à pose de descanso.
            Vector3 paraBoca = new Vector3(-posicaoDescanso.x * 0.85f, 0.13f, -0.23f);
            Vector3 rotBoca = consumindoBebida
                ? new Vector3(-34f, -26f, 26f)
                : new Vector3(-18f, -28f, 22f);

            // Movimento curto de mordida ou gole enquanto está na boca.
            float gesto = 0f;
            if (t > 0.25f && t < 0.78f)
            {
                float u = (t - 0.25f) / 0.53f;
                gesto = consumindoBebida
                    ? Mathf.Sin(u * Mathf.PI)
                    : Mathf.Sin(u * Mathf.PI * 4f) * 0.5f + 0.5f;
            }

            pos += paraBoca * peso;
            pos.y += gesto * (consumindoBebida ? 0.015f : -0.018f) * peso;
            pos.z -= gesto * 0.02f * peso;

            rot += rotBoca * peso;
            rot.x += gesto * (consumindoBebida ? -14f : 8f) * peso;
        }

        private void SomarTroca(ref Vector3 pos, ref Vector3 rot)
        {
            if (tempoTroca <= 0f) return;
            float t = 1f - tempoTroca / DuracaoTroca; // 0 -> 1 em 0,25 s
            // Abaixa rápido nos primeiros 45% e sobe de volta na segunda metade.
            float mergulho = t < 0.45f
                ? Suave(t / 0.45f)
                : 1f - Suave((t - 0.45f) / 0.55f);

            pos.y -= 0.28f * mergulho;
            pos.z -= 0.07f * mergulho;
            rot.x += 34f * mergulho;
            rot.z -= 12f * mergulho;
        }

        // ---------- Matemática ----------

        private static float Suave(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Integração analítica de mola harmônica amortecida (estável em qualquer taxa de quadros,
        /// com overshoot cartoon quando amortecimento &lt; 1 e zero alocação).
        /// </summary>
        private static void AtualizarMola(
            ref Vector3 atual,
            ref Vector3 velocidade,
            Vector3 alvo,
            float frequencia,
            float amortecimento,
            float dt)
        {
            Vector3 x0 = atual - alvo;
            Vector3 v0 = velocidade;

            if (amortecimento < 0.999f)
            {
                float omegaD = frequencia * Mathf.Sqrt(1f - amortecimento * amortecimento);
                float decaimento = Mathf.Exp(-amortecimento * frequencia * dt);
                float c = Mathf.Cos(omegaD * dt);
                float s = Mathf.Sin(omegaD * dt);
                float invOmegaD = 1f / omegaD;
                float zetaOmega = amortecimento * frequencia;
                float omega2 = frequencia * frequencia;

                Vector3 termoPos = (v0 + x0 * zetaOmega) * invOmegaD;
                Vector3 termoVel = (v0 * zetaOmega + x0 * omega2) * invOmegaD;

                atual = alvo + (x0 * c + termoPos * s) * decaimento;
                velocidade = (v0 * c - termoVel * s) * decaimento;
            }
            else
            {
                float decaimento = Mathf.Exp(-frequencia * dt);
                Vector3 combinado = v0 + x0 * frequencia;

                atual = alvo + (x0 + combinado * dt) * decaimento;
                velocidade = (v0 - combinado * (frequencia * dt)) * decaimento;
            }
        }
    }
}
