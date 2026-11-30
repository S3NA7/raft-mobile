using Jogo.Construcao;
using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Jogador em primeira pessoa: anda, olha, pula e nada.
    ///
    /// Em cima da jangada ele anda nas coordenadas da própria jangada (o piso balança
    /// e se move, e ele vai junto sem escorregar nem atravessar o chão). Fora dela
    /// (água, ilha) usa o CharacterController normal do Unity.
    /// </summary>
    [DefaultExecutionOrder(50)] // depois da flutuação da jangada
    [RequireComponent(typeof(CharacterController))]
    public partial class JogadorControle : MonoBehaviour
    {
        [SerializeField] private Transform cabeca;
        [SerializeField] private Jangada jangada;
        [SerializeField] private float velocidadeAndar = 3.2f;
        [SerializeField] private float velocidadeNadar = 2.2f;
        [SerializeField] private float alturaPulo = 1.0f;
        [SerializeField] private float gravidade = -18f;

        private CharacterController controlador;
        private SensacaoCamera sensacaoCamera;
        private float yaw;
        private float pitch;
        private float velocidadeVertical;

        // Em cima de uma plataforma (jangada ou navio, E9): anda nas coordenadas locais dela.
        private IPlataforma plataforma;
        private Vector3 posicaoLocal; // x/z no piso; y = altura local (na jangada o piso é y = 0)
        private float pisoAtual;      // altura local do último piso pisado
        private float rumoDaPlataforma;
        private Vector3 velocidadeHerdada; // m/s no plano, herdada ao pular/cair de uma plataforma

        public Transform Cabeca => cabeca;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public bool Nadando { get; private set; }
        /// <summary>Movimento medido pelo controlador; a animação filtra o empuxo sem comando.</summary>
        public Vector3 VelocidadeMovimento => controlador != null && controlador.enabled
            ? controlador.velocity : Vector3.zero;
        public float VelocidadeNadoReferencia => velocidadeNadar;

        // ---------- Mergulho (E8): olhar para baixo + ir para a frente desce; Pular ou olhar para cima sobe ----------
        public const string IdTanqueOxigenio = "tanque_oxigenio";
        public const string IdNadadeiras = "nadadeiras";
        private const float ProfundidadeMaxima = 14f;
        private Jogo.Sobrevivencia.LogicaOxigenio oxigenio = Jogo.Sobrevivencia.LogicaOxigenio.Cheio(false);
        private bool avisouSemAr;

        /// <summary>Fôlego atual (0..1) e se a cabeça está embaixo d'água, para a barra da HUD.</summary>
        public float FracaoOxigenio => oxigenio.Fracao;
        public bool CabecaSubmersa { get; private set; }
        public bool NaJangada => plataforma != null && plataforma.IdPlataforma == PlataformaJangada.Id;
        public bool NaPlataforma => plataforma != null;
        public IPlataforma Plataforma => plataforma;
        public Vector3 PosicaoLocalNaPlataforma => posicaoLocal;
        public bool NaIlha { get; private set; }

        private void Awake()
        {
            controlador = GetComponent<CharacterController>();
            if (jangada == null) jangada = FindAnyObjectByType<Jangada>();
            if (jangada != null && jangada.GetComponent<PlataformaJangada>() == null) jangada.gameObject.AddComponent<PlataformaJangada>();
            yaw = transform.eulerAngles.y;

            if (cabeca != null)
            {
                sensacaoCamera = GetComponent<SensacaoCamera>();
                if (sensacaoCamera == null) sensacaoCamera = gameObject.AddComponent<SensacaoCamera>();
                sensacaoCamera.Configurar(this, cabeca, jangada);
            }
        }

        /// <summary>Coloca o jogador num ponto (ao carregar o jogo, reaparecer ou subir na jangada).</summary>
        public void Teleportar(Vector3 posicao, float novoYaw, bool manterOlhar = false)
        {
            SairDaPlataforma(false);
            velocidadeHerdada = Vector3.zero;
            controlador.enabled = false;
            transform.position = posicao;
            controlador.enabled = true;
            yaw = novoYaw;
            if (!manterOlhar) pitch = 0f;
            velocidadeVertical = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            TentarEntrarNaPlataforma(); // se o ponto é em cima da jangada (ou do navio), já fica nela
            if (sensacaoCamera != null) sensacaoCamera.ReiniciarMovimento();
        }

        /// <summary>Põe o jogador direto no piso de uma plataforma (navio restaurado do save, prancha).</summary>
        public void EntrarNaPlataforma(IPlataforma nova, Vector3 local)
        {
            if (nova == null || nova.Referencia == null) return;
            if (!nova.PisoEm(local, out float piso)) return;
            SairDaPlataforma(false);
            controlador.enabled = false;
            plataforma = nova;
            Nadando = false;
            NaIlha = false;
            posicaoLocal = new Vector3(local.x, piso, local.z);
            pisoAtual = piso;
            velocidadeVertical = 0f;
            velocidadeHerdada = Vector3.zero;
            rumoDaPlataforma = nova.Referencia.eulerAngles.y;
            transform.position = nova.Referencia.TransformPoint(posicaoLocal);
            if (sensacaoCamera != null) sensacaoCamera.ReiniciarMovimento();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // A plataforma pode ter sumido (navio afundou/removido): volta para a física normal.
            if (plataforma != null && (PlataformaSumiu(plataforma) || plataforma.Referencia == null ||
                !plataforma.Referencia.gameObject.activeInHierarchy || (plataforma is Behaviour b && !b.isActiveAndEnabled)))
                SairDaPlataforma(false);

            // Girar junto com a plataforma.
            if (plataforma != null)
            {
                float rumo = plataforma.Referencia.eulerAngles.y;
                yaw += Mathf.DeltaAngle(rumoDaPlataforma, rumo);
                rumoDaPlataforma = rumo;
            }

            // Olhar.
            yaw += Entrada.Olhar.x;
            pitch = Mathf.Clamp(pitch - Entrada.Olhar.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cabeca.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector2 mover = Vector2.ClampMagnitude(Entrada.Mover, 1f);
            Vector3 direcao = transform.right * mover.x + transform.forward * mover.y;

            if (plataforma != null) { AndarNaPlataforma(direcao, dt); AtualizarOxigenio(Ondas.Instancia, dt); } // no piso o ar enche
            else AndarLivre(direcao, dt);

            if (sensacaoCamera != null) sensacaoCamera.AtualizarCamera(dt, pitch);
        }

        // ---------- Em cima de uma plataforma (jangada ou navio) ----------

        private void AndarNaPlataforma(Vector3 direcao, float dt)
        {
            Nadando = false;
            NaIlha = false;
            Transform referencia = plataforma.Referencia;

            // Movimento no plano do piso, sem atravessar paredes.
            Vector3 passo = referencia.InverseTransformDirection(direcao * velocidadeAndar * dt);
            var interior = plataforma as IPlataformaInterior;
            if (interior != null)
            {
                if (SubirEscadaDeMao(interior, passo, dt))
                {
                    transform.position = referencia.TransformPoint(posicaoLocal);
                    return;
                }
                AndarEmPassosCurtos(passo);
            }
            else Andar(passo);

            // Pulo (altura acima do piso).
            if (Entrada.Pular && posicaoLocal.y <= pisoAtual) velocidadeVertical = Mathf.Sqrt(2f * alturaPulo * -gravidade);
            float alturaAntes = posicaoLocal.y;
            velocidadeVertical += gravidade * dt;
            posicaoLocal.y += velocidadeVertical * dt;
            if (interior != null && velocidadeVertical > 0f) BaterNoTeto(interior, alturaAntes);

            // Procura o piso a partir da MAIOR altura do quadro. Num quadro longo (travada, volta do segundo plano) a
            // queda passa de um degrau (0,45 m a partir de ~0,158 s) e, procurando já de baixo, o convés "sumia" e o
            // jogador atravessava o piso (ConvesQuadroLongoTestes).
            Vector3 consulta = posicaoLocal;
            consulta.y = Mathf.Max(alturaAntes, posicaoLocal.y);
            bool temPiso = plataforma.PisoEm(consulta, out float piso);
            float chao = temPiso ? piso : pisoAtual;
            if (posicaoLocal.y <= chao)
            {
                if (temPiso)
                {
                    posicaoLocal.y = piso;
                    pisoAtual = piso;
                    velocidadeVertical = 0f;
                }
                else
                {
                    // Saiu pela borda: outra plataforma logo ali (prancha, navio encostado)? Troca no mesmo quadro.
                    Vector3 mundo = referencia.TransformPoint(posicaoLocal);
                    if (RegistroPlataformas.Escolher(mundo, plataforma, out IPlataforma outra, out Vector3 localOutra))
                    {
                        TrocarPara(outra, localOutra);
                        return;
                    }
                    // Senão cai na água com a física normal.
                    transform.position = mundo;
                    SairDaPlataforma(true);
                    return;
                }
            }

            transform.position = referencia.TransformPoint(posicaoLocal);
        }

        private void Andar(Vector3 passo)
        {
            if (!plataforma.Bloqueia(posicaoLocal, new Vector3(passo.x, 0f, 0f))) posicaoLocal.x += passo.x;
            if (!plataforma.Bloqueia(posicaoLocal, new Vector3(0f, 0f, passo.z))) posicaoLocal.z += passo.z;
        }

        /// <summary>Maior passo na rampa da escada: 0,25 m sobe 0,4 m, menos que o degrau de 0,45 m.</summary>
        private const float PassoNaRampa = 0.25f;
        private const float AlturaCabeca = 1.75f;
        private const float VelocidadeEscadaDeMao = 1.8f;

        /// <summary>
        /// Num quadro longo, o passo inteiro passaria por cima do degrau da escada: anda em pedaços, acertando a altura
        /// em cada um. Andando, os pés acompanham a rampa também na descida, sem "cair" a cada quadro.
        /// </summary>
        private void AndarEmPassosCurtos(Vector3 passo)
        {
            bool noChao = velocidadeVertical <= 0f && posicaoLocal.y <= pisoAtual + 0.001f;
            int partes = Mathf.Clamp(Mathf.CeilToInt(new Vector2(passo.x, passo.z).magnitude / PassoNaRampa), 1, 16);
            passo /= partes;
            for (int i = 0; i < partes; i++)
            {
                Andar(passo);
                if (!noChao || !plataforma.PisoEm(posicaoLocal, out float piso)) continue;
                if (Mathf.Abs(piso - posicaoLocal.y) > 0.45f) continue; // buraco ou andar de baixo: cai normalmente
                posicaoLocal.y = pisoAtual = piso;
            }
        }

        private void BaterNoTeto(IPlataformaInterior interior, float alturaAntes)
        {
            Vector3 antes = posicaoLocal;
            antes.y = alturaAntes;
            if (!interior.TetoEm(antes, out float teto)) return;
            float limite = Mathf.Max(alturaAntes, teto - AlturaCabeca);
            if (posicaoLocal.y <= limite) return;
            posicaoLocal.y = limite;
            velocidadeVertical = 0f;
        }

        /// <summary>
        /// Escada de mão: andar para a escada sobe, andar para trás desce e parado fica pendurado. Pular solta. No topo,
        /// seguir em frente pisa no andar de cima. Devolve true enquanto o jogador está agarrado nela.
        /// </summary>
        private bool SubirEscadaDeMao(IPlataformaInterior interior, Vector3 passo, float dt)
        {
            if (Time.time < soltarEscadaAte || !interior.EscadaDeMaoEm(posicaoLocal, out Vector3 paraCima, out float topo)) return false;
            float rapidez = dt > 0f ? Mathf.Clamp((passo.x * paraCima.x + passo.z * paraCima.z) / (velocidadeAndar * dt), -1f, 1f) : 0f;
            bool temPiso = interior.PisoEm(posicaoLocal, out float piso);
            bool noPiso = temPiso && posicaoLocal.y - piso < 0.05f && velocidadeVertical <= 0f;
            // Em pé num piso, só começa a subir andando para a escada. No andar de cima, ela é chão normal.
            if (noPiso && (rapidez <= 0.3f || piso > topo - 0.5f)) return false;
            if (Entrada.Pular && !noPiso)
            {
                soltarEscadaAte = Time.time + 0.5f;
                velocidadeVertical = 0f;
                return false;
            }

            velocidadeVertical = 0f;
            float novaAltura = posicaoLocal.y + (Mathf.Abs(rapidez) > 0.15f ? rapidez * VelocidadeEscadaDeMao * dt : 0f);
            if (temPiso && novaAltura <= piso)
            {
                posicaoLocal.y = pisoAtual = piso; // chegou ao chão: anda normalmente no próximo quadro
                return rapidez < 0f;
            }
            posicaoLocal.y = Mathf.Min(novaAltura, topo);
            if (posicaoLocal.y >= topo - 0.02f && rapidez > 0.15f)
            {
                posicaoLocal.y = topo;
                Andar(paraCima * (rapidez * velocidadeAndar * dt));
                if (interior.PisoEm(posicaoLocal, out float cima) && Mathf.Abs(cima - topo) < 0.05f) pisoAtual = cima;
            }
            return true;
        }

        private float soltarEscadaAte = -1f;

        /// <summary>Troca de plataforma sem teleporte visível: mesma posição no mundo, novo espaço local.</summary>
        private void TrocarPara(IPlataforma nova, Vector3 local)
        {
            Nadando = false;
            NaIlha = false;
            nova.PisoEm(local, out float piso);
            plataforma = nova;
            posicaoLocal = new Vector3(local.x, Mathf.Max(piso, local.y), local.z);
            pisoAtual = piso;
            velocidadeVertical = 0f;
            rumoDaPlataforma = nova.Referencia.eulerAngles.y;
            transform.position = nova.Referencia.TransformPoint(posicaoLocal);
        }

        private void TentarEntrarNaPlataforma()
        {
            if (plataforma != null || velocidadeVertical > 0.1f) return;
            if (!RegistroPlataformas.Escolher(transform.position, null, out IPlataforma nova, out Vector3 local)) return;

            controlador.enabled = false; // em cima da plataforma quem move é este script
            velocidadeHerdada = Vector3.zero;
            TrocarPara(nova, local);
        }

        /// <summary>Objeto do Unity destruído: a interface continua "não nula" em C#.</summary>
        private static bool PlataformaSumiu(IPlataforma p) => p is Object o && o == null;

        /// <summary>Fôlego cheio (acordar depois do desmaio, reaparecer).</summary>
        public void EncherOxigenio()
        {
            Partida partida = Partida.Instancia;
            oxigenio = Jogo.Sobrevivencia.LogicaOxigenio.Cheio(partida != null && partida.Inventario.Quantidade(IdTanqueOxigenio) > 0);
            avisouSemAr = false;
        }

        private void SairDaPlataforma(bool herdarVelocidade)
        {
            if (plataforma == null) return;
            if (herdarVelocidade && PlataformaSumiu(plataforma)) herdarVelocidade = false;
            if (herdarVelocidade)
            {
                Vector3 v = plataforma.Velocidade;
                velocidadeHerdada = new Vector3(v.x, 0f, v.z);
            }
            plataforma = null;
            controlador.enabled = true;
        }

        // ---------- Água e ilha ----------

        private void AndarLivre(Vector3 direcao, float dt)
        {
            Ondas ondas = Ondas.Instancia;
            float agua = ondas != null ? ondas.AlturaEm(transform.position) : 0f;
            float pes = transform.position.y;
            bool estavaNadando = Nadando;
            Nadando = Nadando ? pes < agua - 0.7f : pes < agua - 1.0f; // margem para não ficar trocando
            if (Nadando && !estavaNadando)
            {
                Vector3 superficie = transform.position;
                superficie.y = agua;
                Respingos.Em(superficie, 1f); // caiu ou pulou no mar
            }

            Vector3 velocidade;
            if (Nadando)
            {
                if (Entrada.Pular && TentarSubir()) return;
                Partida partidaNado = Partida.Instancia;
                bool nadadeiras = partidaNado != null && partidaNado.Inventario.Quantidade(IdNadadeiras) > 0;
                float rapidez = velocidadeNadar * (nadadeiras ? 1.4f : 1f);

                // Intenção vertical: olhar para baixo/cima indo para a frente; Pular sobe.
                float frente = direcao.sqrMagnitude > 0.01f ? Vector3.Dot(direcao.normalized, Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward) : 0f;
                float vertical = 0f;
                if (frente > 0.2f && Mathf.Abs(pitch) > 20f) vertical = -Mathf.Sin(pitch * Mathf.Deg2Rad) * frente;
                if (Entrada.PularSegurando) vertical = 1f;

                float superficie = agua - 1.25f; // cabeça para fora d'água
                float fundo = agua - ProfundidadeMaxima;
                if (vertical < -0.05f || pes < superficie - 0.35f)
                {
                    // Mergulhando: segue a intenção; parado, sobe devagar (empuxo) até a superfície.
                    float alvoVertical = vertical != 0f ? vertical * rapidez : 0.45f;
                    velocidadeVertical = Mathf.Lerp(velocidadeVertical, alvoVertical, 1f - Mathf.Exp(-4f * dt));
                    if (pes <= fundo && velocidadeVertical < 0f) velocidadeVertical = 0f;
                    if (pes >= superficie && velocidadeVertical > 0f)
                        velocidadeVertical = Mathf.Lerp(velocidadeVertical, (superficie - pes) * 3f, 1f - Mathf.Exp(-6f * dt));
                }
                else
                {
                    // Boia com a cabeça para fora da água.
                    velocidadeVertical = Mathf.Lerp(velocidadeVertical, (superficie - pes) * 3f, 1f - Mathf.Exp(-6f * dt));
                }
                velocidade = direcao * rapidez;
            }
            else
            {
                if (controlador.isGrounded && velocidadeVertical < 0f) velocidadeVertical = -2f;
                if (Entrada.Pular && controlador.isGrounded) velocidadeVertical = Mathf.Sqrt(2f * alturaPulo * -gravidade);
                velocidadeVertical += gravidade * dt;
                velocidade = direcao * velocidadeAndar;
            }

            // Velocidade herdada da plataforma (pulou ou caiu dela): some devagar no chão e na água.
            if (velocidadeHerdada.sqrMagnitude > 1e-4f)
            {
                velocidade += velocidadeHerdada;
                if (Nadando || controlador.isGrounded) velocidadeHerdada = Vector3.Lerp(velocidadeHerdada, Vector3.zero, 1f - Mathf.Exp(-3f * dt));
            }
            else velocidadeHerdada = Vector3.zero;

            velocidade.y = velocidadeVertical;
            controlador.Move(velocidade * dt);
            AtualizarOxigenio(ondas, dt);

            // Ilha embaixo dos pés?
            NaIlha = false;
            Vector3 origem = transform.position + Vector3.up * 0.35f;
            if (Physics.SphereCast(origem, 0.25f, Vector3.down, out RaycastHit chao, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                NaIlha = chao.collider.GetComponentInParent<Ilha>() != null;
            }

            // Caiu em cima da jangada ou do navio (pulando ou voltando)?
            if (!Nadando) TentarEntrarNaPlataforma();
        }

        /// <summary>Fôlego (E8): gasta com a cabeça submersa, enche na superfície; sem ar, afoga (dano contínuo).</summary>
        private void AtualizarOxigenio(Ondas ondas, float dt)
        {
            Vector3 olhos = cabeca != null ? cabeca.position : transform.position + Vector3.up * 1.6f;
            float aguaOlhos = ondas != null ? ondas.AlturaEm(olhos) : 0f;
            CabecaSubmersa = olhos.y < aguaOlhos - 0.05f;
            Partida partida = Partida.Instancia;
            bool tanque = partida != null && partida.Inventario.Quantidade(IdTanqueOxigenio) > 0;
            float dano = oxigenio.Atualizar(dt, CabecaSubmersa, tanque);
            if (dano > 0f && partida != null)
            {
                if (!avisouSemAr)
                {
                    avisouSemAr = true;
                    partida.Avisar(Textos.T("aviso.sem_ar"));
                    Jogo.Audio.SistemaAudio.Tocar("sem_ar", olhos);
                }
                partida.DanoNoJogador(new Jogo.Combate.Dano(dano * dt, Jogo.Combate.TipoDano.Afogamento, Jogo.Combate.Faccao.Neutro, "agua"));
            }
            else if (!CabecaSubmersa) avisouSemAr = false;
        }

        /// <summary>Nadando perto da borda (ou da escada do navio) e apertando Pular: sobe.</summary>
        private bool TentarSubir()
        {
            var ativas = RegistroPlataformas.Ativas;
            float melhor = float.MaxValue;
            Vector3 destino = default;
            bool achou = false;
            for (int i = 0; i < ativas.Count; i++)
            {
                IPlataforma p = ativas[i];
                if (p == null || p.Referencia == null || !p.PontoDeSubida(transform.position, out Vector3 alvo)) continue;
                float d = (alvo - transform.position).sqrMagnitude;
                if (d < melhor) { melhor = d; destino = alvo; achou = true; }
            }
            if (!achou) return false;
            Teleportar(destino, yaw, true);
            return true;
        }
    }
}
