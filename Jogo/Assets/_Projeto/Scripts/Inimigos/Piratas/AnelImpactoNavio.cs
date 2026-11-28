using Jogo.Construcao;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Aviso visual de onde e quando a bala do canhão pirata vai cair (M2-02, GDD 11.2):
    /// - Aro externo fixo no raio real do dano, com contraste duplo (borda escura + aro âmbar/vermelho)
    ///   legível contra espuma branca e na tempestade;
    /// - Preenchimento interno progressivo que chega exatamente à borda no instante do impacto da bala;
    /// - Acompanha a fundação da jangada ou a altura/inclinação da onda via <see cref="Ondas.AlturaEm"/>;
    /// - 100% reaproveitado no <see cref="PoolPiratas"/>, zero lixo por quadro, cores via MaterialPropertyBlock.
    /// </summary>
    public sealed class AnelImpactoNavio : MonoBehaviour
    {
        private static readonly int IdCorBase = Shader.PropertyToID("_CorBase");
        private static readonly int IdCorBrilho = Shader.PropertyToID("_CorBrilho");
        private static readonly int IdIntensidade = Shader.PropertyToID("_Intensidade");
        private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

        private static readonly Color CorBordaEscura = new Color(0.11f, 0.025f, 0.025f, 1f);
        private static readonly Color CorBordaEscuraBrilho = new Color(0.20f, 0.045f, 0.04f, 1f);
        private static readonly Color CorAroAmbar = new Color(1.00f, 0.62f, 0.14f, 1f);
        private static readonly Color CorAroUrgente = new Color(0.98f, 0.18f, 0.12f, 1f);
        private static readonly Color CorBrilhoAmbar = new Color(1.00f, 0.90f, 0.50f, 1f);
        private static readonly Color CorBrilhoUrgente = new Color(1.00f, 0.62f, 0.44f, 1f);
        private static readonly Color CorPreenchimentoAmbar = new Color(1.00f, 0.66f, 0.14f, 0.34f);
        private static readonly Color CorPreenchimentoVermelho = new Color(0.96f, 0.16f, 0.10f, 0.76f);

        [SerializeField] private Renderer desenhoAroExterno;
        [SerializeField] private Renderer desenhoBordaEscura;
        [SerializeField] private Transform preenchimento;
        [SerializeField] private Renderer desenhoPreenchimento;

        private Renderer[] desenhosFallback;
        private MaterialPropertyBlock bloco;
        private Jangada jangadaAlvo;
        private Vector2Int celulaAlvo;
        private bool mirandoJangada;
        private Vector3 pontoAgua;
        private Vector3 pontoImpactoVoo;
        private float raioFinal = 2.2f;
        private float progresso;
        private bool emVoo;
        private float tempoVoo;
        private float duracaoVoo;
        private float progressoInicioVoo;

        /// <summary>Posição atual no mundo onde o impacto vai acontecer.</summary>
        public Vector3 PosicaoAlvo { get; private set; }

        /// <summary>Usado pelo editor MontarNavio para ligar as camadas do prefab.</summary>
        public void ConfigurarPrefab(
            Renderer aroExterno,
            Renderer bordaEscura,
            Transform novoPreenchimento,
            Renderer rendererPreenchimento)
        {
            desenhoAroExterno = aroExterno;
            desenhoBordaEscura = bordaEscura;
            preenchimento = novoPreenchimento;
            desenhoPreenchimento = rendererPreenchimento;
        }

        private void Awake()
        {
            bloco = new MaterialPropertyBlock();
            if (desenhoAroExterno == null)
                desenhosFallback = GetComponentsInChildren<Renderer>(true);
            AplicarCores(0f);
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;

        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            emVoo = false;
            tempoVoo = 0f;
            duracaoVoo = 0f;
            progressoInicioVoo = 0f;
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            pontoAgua += deslocamento;
            pontoImpactoVoo += deslocamento;
            PosicaoAlvo += deslocamento;
        }

        /// <summary>Cola o anel em cima de uma fundação da jangada.</summary>
        public void MirarNaJangada(Jangada jangada, Vector2Int celula, float raio)
        {
            jangadaAlvo = jangada;
            celulaAlvo = celula;
            mirandoJangada = jangada != null;
            raioFinal = Mathf.Max(0.5f, raio);
            emVoo = false;
            tempoVoo = 0f;
            duracaoVoo = 0f;
            progressoInicioVoo = 0f;
            progresso = 0f;
            Atualizar(0f);
        }

        /// <summary>Cola o anel na superfície do mar (acompanha Ondas.AlturaEm e inclinação da onda).</summary>
        public void MirarNaAgua(Vector3 posicaoMundo, float raio)
        {
            jangadaAlvo = null;
            mirandoJangada = false;
            pontoAgua = new Vector3(posicaoMundo.x, 0f, posicaoMundo.z);
            raioFinal = Mathf.Max(0.5f, raio);
            emVoo = false;
            tempoVoo = 0f;
            duracaoVoo = 0f;
            progressoInicioVoo = 0f;
            progresso = 0f;
            Atualizar(0f);
        }

        /// <summary>
        /// Chamado no instante do disparo do canhão: trava o ponto de queda e continua o preenchimento
        /// até 1,0 exatamente quando a bala atinge o alvo, devolvendo o anel ao pool em seguida.
        /// </summary>
        public void IniciarVoo(float duracao, float progressoInicial, Vector3 pontoImpacto)
        {
            duracaoVoo = Mathf.Max(0.1f, duracao);
            progressoInicioVoo = Mathf.Clamp01(progressoInicial);
            pontoImpactoVoo = pontoImpacto;
            pontoAgua = new Vector3(pontoImpacto.x, 0f, pontoImpacto.z);
            PosicaoAlvo = pontoImpacto;
            tempoVoo = 0f;
            emVoo = true;
            Atualizar(progressoInicioVoo);
        }

        private void Update()
        {
            if (!emVoo) return;
            tempoVoo += Time.deltaTime;
            float tVoo = Mathf.Clamp01(tempoVoo / duracaoVoo);
            Atualizar(Mathf.Lerp(progressoInicioVoo, 1f, tVoo));

            if (tempoVoo >= duracaoVoo)
            {
                emVoo = false;
                PoolPiratas.DevolverAnel(this);
            }
        }

        /// <summary>Atualiza posição, inclinação na onda, escala do preenchimento e cores (progresso 0..1).</summary>
        public void Atualizar(float novoProgresso)
        {
            progresso = Mathf.Clamp01(novoProgresso);

            if (emVoo)
            {
                PosicionarNoPontoTravado();
            }
            else if (mirandoJangada && jangadaAlvo != null && jangadaAlvo.Ocupada(celulaAlvo))
            {
                Vector3 basePeca = jangadaAlvo.PosicaoMundo(celulaAlvo);
                PosicaoAlvo = basePeca;
                transform.SetPositionAndRotation(
                    basePeca + jangadaAlvo.transform.up * 0.08f,
                    jangadaAlvo.transform.rotation);
            }
            else
            {
                // Se a peça foi destruída durante o aviso, cai para a água no último ponto conhecido.
                if (mirandoJangada)
                {
                    mirandoJangada = false;
                    pontoAgua = new Vector3(PosicaoAlvo.x, 0f, PosicaoAlvo.z);
                }
                PosicionarNaOnda(pontoAgua);
            }

            if (preenchimento != null)
            {
                // Raiz fixa no raio real do dano: o jogador lê o alcance exato desde t = 0.
                float pulsoBorda = progresso > 0.80f ? 1f + Mathf.Sin(progresso * 58f) * 0.035f : 1f;
                float escalaRaiz = raioFinal * pulsoBorda;
                transform.localScale = new Vector3(escalaRaiz, 1f, escalaRaiz);

                // Preenchimento interno cresce suavemente até encostar na borda exatamente em progresso = 1.
                float escalaPreenchimento = Mathf.Lerp(0.08f, 1f, progresso);
                preenchimento.localScale = new Vector3(escalaPreenchimento, 1f, escalaPreenchimento);
            }
            else
            {
                // Compatibilidade com prefab antigo (sem filho Preenchimento).
                const float RaioModeloAnel = 1.50f;
                float escala = Mathf.Lerp(0.30f, raioFinal / RaioModeloAnel, progresso);
                if (progresso > 0.72f) escala *= 1f + Mathf.Sin(progresso * 45f) * 0.06f;
                transform.localScale = new Vector3(escala, 1f, escala);
            }

            AplicarCores(progresso);
        }

        private void PosicionarNoPontoTravado()
        {
            if (mirandoJangada && jangadaAlvo != null && jangadaAlvo.Ocupada(celulaAlvo))
            {
                Vector3 basePeca = jangadaAlvo.PosicaoMundo(celulaAlvo);
                float dx = basePeca.x - pontoImpactoVoo.x;
                float dz = basePeca.z - pontoImpactoVoo.z;
                // Enquanto a fundação ainda estiver sob o ponto de queda, mantém o anel apoiado sobre o convés.
                if (dx * dx + dz * dz <= 1.44f)
                {
                    PosicaoAlvo = new Vector3(pontoImpactoVoo.x, basePeca.y, pontoImpactoVoo.z);
                    transform.SetPositionAndRotation(
                        PosicaoAlvo + jangadaAlvo.transform.up * 0.08f,
                        jangadaAlvo.transform.rotation);
                    return;
                }
            }

            PosicionarNaOnda(pontoImpactoVoo);
        }

        private void PosicionarNaOnda(Vector3 pontoXZ)
        {
            Ondas ondas = Ondas.Instancia;
            if (ondas == null)
            {
                PosicaoAlvo = new Vector3(pontoXZ.x, 0f, pontoXZ.z);
                transform.SetPositionAndRotation(new Vector3(pontoXZ.x, 0.10f, pontoXZ.z), Quaternion.identity);
                return;
            }

            float amostra = Mathf.Max(0.6f, raioFinal * 0.55f);
            float yC = ondas.AlturaEm(pontoXZ);
            float yL = ondas.AlturaEm(new Vector3(pontoXZ.x - amostra, 0f, pontoXZ.z));
            float yR = ondas.AlturaEm(new Vector3(pontoXZ.x + amostra, 0f, pontoXZ.z));
            float yB = ondas.AlturaEm(new Vector3(pontoXZ.x, 0f, pontoXZ.z - amostra));
            float yF = ondas.AlturaEm(new Vector3(pontoXZ.x, 0f, pontoXZ.z + amostra));

            float yMedia = (yL + yR + yB + yF) * 0.25f;
            float ySuperficie = Mathf.Max(yC, yMedia);

            float invPasso = 0.5f / amostra;
            Vector3 normal = new Vector3((yL - yR) * invPasso, 1f, (yB - yF) * invPasso).normalized;
            Quaternion rotOnda = Quaternion.FromToRotation(Vector3.up, normal);

            PosicaoAlvo = new Vector3(pontoXZ.x, yC, pontoXZ.z);
            transform.SetPositionAndRotation(
                new Vector3(pontoXZ.x, ySuperficie + 0.11f, pontoXZ.z),
                rotOnda);
        }

        private void AplicarCores(float t)
        {
            if (bloco == null) return;

            // Transição âmbar → vermelho vivo com pulso de urgência nos últimos instantes antes da queda.
            float tUrgencia = Mathf.Clamp01((t - 0.35f) / 0.65f);
            float pulso = t > 0.78f ? 0.5f + 0.5f * Mathf.Sin(t * 62f) : 0f;

            Color corAro = Color.Lerp(CorAroAmbar, CorAroUrgente, tUrgencia);
            Color corBrilhoAro = Color.Lerp(CorBrilhoAmbar, CorBrilhoUrgente, tUrgencia);
            if (pulso > 0f)
            {
                corAro = Color.Lerp(corAro, Color.white, pulso * 0.28f);
                corBrilhoAro = Color.Lerp(corBrilhoAro, Color.white, pulso * 0.45f);
            }
            float intensidadeAro = Mathf.Lerp(1.65f, 2.55f, tUrgencia) + pulso * 0.45f;

            if (desenhoBordaEscura != null)
            {
                bloco.Clear();
                bloco.SetColor(IdCorBase, CorBordaEscura);
                bloco.SetColor(IdCorBrilho, CorBordaEscuraBrilho);
                bloco.SetFloat(IdIntensidade, 0.85f);
                desenhoBordaEscura.SetPropertyBlock(bloco);
            }

            if (desenhoAroExterno != null)
            {
                bloco.Clear();
                bloco.SetColor(IdCorBase, corAro);
                bloco.SetColor(IdCorBrilho, corBrilhoAro);
                bloco.SetFloat(IdIntensidade, intensidadeAro);
                bloco.SetColor(IdBaseColor, corAro);
                desenhoAroExterno.SetPropertyBlock(bloco);
            }
            else if (desenhosFallback != null)
            {
                bloco.Clear();
                bloco.SetColor(IdCorBase, corAro);
                bloco.SetColor(IdCorBrilho, corBrilhoAro);
                bloco.SetFloat(IdIntensidade, intensidadeAro);
                bloco.SetColor(IdBaseColor, corAro);
                for (int i = 0; i < desenhosFallback.Length; i++)
                {
                    if (desenhosFallback[i] != null)
                        desenhosFallback[i].SetPropertyBlock(bloco);
                }
            }

            if (desenhoPreenchimento != null)
            {
                Color corDisco = Color.Lerp(CorPreenchimentoAmbar, CorPreenchimentoVermelho, t);
                if (pulso > 0f) corDisco = Color.Lerp(corDisco, new Color(1f, 0.90f, 0.55f, 0.85f), pulso * 0.25f);
                bloco.Clear();
                bloco.SetColor(IdBaseColor, corDisco);
                bloco.SetColor(IdCorBase, corDisco);
                desenhoPreenchimento.SetPropertyBlock(bloco);
            }
        }
    }
}
