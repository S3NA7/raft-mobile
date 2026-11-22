using Jogo.Construcao;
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
    public class JogadorControle : MonoBehaviour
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

        // Em cima da jangada
        private bool naJangada;
        private Vector3 posicaoLocal; // x/z no piso da jangada; y = altura acima do piso (pulo)
        private float rumoDaJangada;

        public Transform Cabeca => cabeca;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public bool Nadando { get; private set; }
        public bool NaJangada => naJangada;
        public bool NaIlha { get; private set; }

        private void Awake()
        {
            controlador = GetComponent<CharacterController>();
            if (jangada == null) jangada = FindAnyObjectByType<Jangada>();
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
            SairDaJangada();
            controlador.enabled = false;
            transform.position = posicao;
            controlador.enabled = true;
            yaw = novoYaw;
            if (!manterOlhar) pitch = 0f;
            velocidadeVertical = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            TentarEntrarNaJangada(); // se o ponto é em cima da jangada, já fica nela
            if (sensacaoCamera != null) sensacaoCamera.ReiniciarMovimento();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Girar junto com a jangada.
            if (naJangada)
            {
                float rumo = jangada.transform.eulerAngles.y;
                yaw += Mathf.DeltaAngle(rumoDaJangada, rumo);
                rumoDaJangada = rumo;
            }

            // Olhar.
            yaw += Entrada.Olhar.x;
            pitch = Mathf.Clamp(pitch - Entrada.Olhar.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cabeca.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector2 mover = Vector2.ClampMagnitude(Entrada.Mover, 1f);
            Vector3 direcao = transform.right * mover.x + transform.forward * mover.y;

            if (naJangada) AndarNaJangada(direcao, dt);
            else AndarLivre(direcao, dt);

            if (sensacaoCamera != null) sensacaoCamera.AtualizarCamera(dt, pitch);
        }

        // ---------- Em cima da jangada ----------

        private void AndarNaJangada(Vector3 direcao, float dt)
        {
            Nadando = false;
            NaIlha = false;

            // Movimento no plano do piso da jangada, sem atravessar paredes.
            Vector3 passo = jangada.transform.InverseTransformDirection(direcao * velocidadeAndar * dt);
            if (!BloqueadoPorParede(new Vector3(passo.x, 0f, 0f))) posicaoLocal.x += passo.x;
            if (!BloqueadoPorParede(new Vector3(0f, 0f, passo.z))) posicaoLocal.z += passo.z;

            // Pulo (altura acima do piso).
            if (Entrada.Pular && posicaoLocal.y <= 0f) velocidadeVertical = Mathf.Sqrt(2f * alturaPulo * -gravidade);
            velocidadeVertical += gravidade * dt;
            posicaoLocal.y += velocidadeVertical * dt;

            bool temPiso = jangada.Ocupada(jangada.CelulaDaPosicaoLocal(posicaoLocal));
            if (posicaoLocal.y <= 0f)
            {
                if (temPiso)
                {
                    posicaoLocal.y = 0f;
                    velocidadeVertical = 0f;
                }
                else
                {
                    // Saiu pela borda: cai na água com a física normal.
                    transform.position = jangada.transform.TransformPoint(posicaoLocal);
                    SairDaJangada();
                    return;
                }
            }

            transform.position = jangada.transform.TransformPoint(posicaoLocal);
        }

        /// <summary>O passo (em um eixo) faria o corpo do jogador cruzar uma borda com parede?</summary>
        private bool BloqueadoPorParede(Vector3 passo)
        {
            if (passo.sqrMagnitude < 1e-8f || posicaoLocal.y > 1.2f) return false; // pulando alto passa por cima
            const float raioCorpo = 0.25f;
            Vector3 direcao = passo.normalized;
            Vector2Int atual = jangada.CelulaDaPosicaoLocal(posicaoLocal);
            Vector2Int destino = jangada.CelulaDaPosicaoLocal(posicaoLocal + passo + direcao * raioCorpo);
            return destino != atual && jangada.ParedeEntre(atual, destino);
        }

        private void TentarEntrarNaJangada()
        {
            if (jangada == null || naJangada || velocidadeVertical > 0.1f) return;

            Vector3 local = jangada.transform.InverseTransformPoint(transform.position);
            if (local.y < -0.3f || local.y > 0.6f) return;
            if (!jangada.Ocupada(jangada.CelulaDaPosicaoLocal(local))) return;

            naJangada = true;
            controlador.enabled = false; // em cima da jangada quem move é este script
            posicaoLocal = new Vector3(local.x, Mathf.Max(0f, local.y), local.z);
            velocidadeVertical = 0f;
            rumoDaJangada = jangada.transform.eulerAngles.y;
            transform.position = jangada.transform.TransformPoint(posicaoLocal);
        }

        private void SairDaJangada()
        {
            if (!naJangada) return;
            naJangada = false;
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
                // Boia com a cabeça para fora da água.
                float alvoY = agua - 1.25f;
                velocidadeVertical = Mathf.Lerp(velocidadeVertical, (alvoY - pes) * 3f, 1f - Mathf.Exp(-6f * dt));
                velocidade = direcao * velocidadeNadar;
                if (Entrada.Pular && TentarSubir()) return;
            }
            else
            {
                if (controlador.isGrounded && velocidadeVertical < 0f) velocidadeVertical = -2f;
                if (Entrada.Pular && controlador.isGrounded) velocidadeVertical = Mathf.Sqrt(2f * alturaPulo * -gravidade);
                velocidadeVertical += gravidade * dt;
                velocidade = direcao * velocidadeAndar;
            }

            velocidade.y = velocidadeVertical;
            controlador.Move(velocidade * dt);

            // Ilha embaixo dos pés?
            NaIlha = false;
            Vector3 origem = transform.position + Vector3.up * 0.35f;
            if (Physics.SphereCast(origem, 0.25f, Vector3.down, out RaycastHit chao, 0.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                NaIlha = chao.collider.GetComponentInParent<Ilha>() != null;
            }

            // Caiu em cima da jangada (pulando ou voltando)?
            if (!Nadando) TentarEntrarNaJangada();
        }

        /// <summary>Nadando perto da borda e apertando Pular: sobe na jangada.</summary>
        private bool TentarSubir()
        {
            if (jangada == null) return false;

            Vector3 local = jangada.transform.InverseTransformPoint(transform.position);
            Vector2Int maisPerto = default;
            float menorDistancia = float.MaxValue;
            foreach (Core.CelulaJangada celula in jangada.Dados.celulas)
            {
                var posicao = new Vector2Int(celula.x, celula.z);
                Vector3 centro = jangada.PosicaoLocal(posicao);
                float distancia = new Vector2(centro.x - local.x, centro.z - local.z).magnitude;
                if (distancia < menorDistancia)
                {
                    menorDistancia = distancia;
                    maisPerto = posicao;
                }
            }

            // Precisa estar encostado na borda (até ~1,2 m de distância da fundação).
            if (menorDistancia > jangada.TamanhoCelula * 0.5f + 1.2f) return false;

            // Não sobe atravessando parede.
            if (BordaFechada(jangada.CelulaDaPosicaoLocal(local), maisPerto)) return false;

            Vector3 alvo = jangada.PosicaoLocal(maisPerto);
            Vector3 deCentroParaJogador = new Vector3(local.x - alvo.x, 0f, local.z - alvo.z);
            float limite = jangada.TamanhoCelula * 0.35f;
            alvo += Vector3.ClampMagnitude(deCentroParaJogador, limite); // fica perto da borda onde subiu

            Teleportar(jangada.transform.TransformPoint(alvo), yaw, true);
            return true;
        }

        /// <summary>
        /// Há parede entre a célula de água onde o jogador está e a fundação onde ele quer subir?
        /// Na quina (diagonal) ele pode subir por qualquer um dos dois lados, então só fecha se os dois tiverem parede.
        /// </summary>
        private bool BordaFechada(Vector2Int daAgua, Vector2Int fundacao)
        {
            Vector2Int d = fundacao - daAgua;
            int distancia = Mathf.Abs(d.x) + Mathf.Abs(d.y);
            if (distancia == 1) return jangada.ParedeEntre(daAgua, fundacao);
            if (distancia == 2 && d.x != 0 && d.y != 0)
            {
                bool ladoX = jangada.ParedeEntre(fundacao - new Vector2Int(d.x, 0), fundacao);
                bool ladoZ = jangada.ParedeEntre(fundacao - new Vector2Int(0, d.y), fundacao);
                return ladoX && ladoZ;
            }
            return false;
        }
    }
}
