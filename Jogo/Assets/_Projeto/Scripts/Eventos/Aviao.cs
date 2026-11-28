using Jogo.Audio;
using Jogo.Efeitos;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Avião da E7 (GDD 12.1 e 0.3): passa em linha reta a 60–110 m de altura cruzando perto da jangada,
    /// com as hélices girando. A janela útil para o sinalizador é de ~12 s em volta do ponto mais perto da
    /// jangada. Ao ver o sinal, balança as asas + dispara clarão curto de confirmação (M2-03) e pede o drop
    /// ao DiretorEncontros. Sem física e zero alocação por quadro.
    /// </summary>
    public class Aviao : MonoBehaviour
    {
        private const float DuracaoBalanco = 2.4f;
        private const float DuracaoClarao = 1.15f;
        private static readonly Color CorClarao = new Color(1.00f, 0.94f, 0.62f, 1f);

        [Range(1, 3)] public int tier = 1;
        [Tooltip("Velocidade em m/s.")] public float velocidade = 42f;
        [Tooltip("Meia janela em segundos em volta do ponto mais perto da jangada (total ~12 s).")]
        public float meiaJanela = 6f;
        [Tooltip("Distância total do voo (m), metade antes e metade depois da jangada.")]
        public float percurso = 1400f;

        private Transform[] helices;
        private Vector3 direcao;
        private Vector3 pontoRota;          // ponto da rota mais perto da jangada (Unity, acompanha a origem)
        private float distanciaPercorrida;
        private float balancar;
        private float claraoRestante;
        private bool soltou;

        private Transform claraoTransform;
        private MeshRenderer claraoRenderer;
        private MaterialPropertyBlock blocoClarao;

        /// <summary>Rota no plano XZ para a regra do sinalizador (dois pontos da reta).</summary>
        public Vector2 RotaA => new Vector2(pontoRota.x - direcao.x * 500f, pontoRota.z - direcao.z * 500f);
        public Vector2 RotaB => new Vector2(pontoRota.x + direcao.x * 500f, pontoRota.z + direcao.z * 500f);

        /// <summary>Está na janela em que um sinal pode ser visto?</summary>
        public bool NaJanela
        {
            get
            {
                float ate = Vector3.Dot(new Vector3(transform.position.x - pontoRota.x, 0f, transform.position.z - pontoRota.z), direcao);
                return Mathf.Abs(ate) <= velocidade * meiaJanela;
            }
        }

        public bool Terminou => circulando ? tempoCirculo >= duracaoCirculo : distanciaPercorrida >= percurso;

        // Passagem especial do final (E12): o avião circula a jangada em vez de cruzar em linha reta.
        private bool circulando;
        private Vector3 centroCirculo;
        private float raioCirculo, anguloCirculo, tempoCirculo, duracaoCirculo;
        public bool Circulando => circulando;

        /// <summary>Final (E12): circula em volta do <paramref name="centro"/> por <paramref name="duracao"/> s.</summary>
        public void IniciarCirculo(Vector3 centro, float raio, float altura, float duracao)
        {
            circulando = true;
            raioCirculo = Mathf.Max(20f, raio);
            duracaoCirculo = duracao;
            tempoCirculo = 0f;
            anguloCirculo = Random.Range(0f, Mathf.PI * 2f);
            centroCirculo = new Vector3(centro.x, altura, centro.z);
            pontoRota = centroCirculo;
            soltou = false;
            balancar = 0f;
            DesligarClarao();
            PosicionarNoCirculo(0f);
            SistemaAudio.Tocar("aviao_motor_longe", transform.position);
        }

        /// <summary>O centro acompanha a jangada (que deriva).</summary>
        public void AtualizarCentro(Vector3 centro) => centroCirculo = new Vector3(centro.x, centroCirculo.y, centro.z);

        /// <summary>Volta a voar reto e vai embora (fim do círculo).</summary>
        public void IrEmbora()
        {
            if (!circulando) return;
            circulando = false;
            pontoRota = transform.position;
            distanciaPercorrida = percurso * 0.5f; // sai pela metade que falta da rota
        }

        /// <summary>Balança as asas e dispara clarão curto de confirmação (viu o sinal) sem pedir drop.</summary>
        public void BalancarAsas()
        {
            DispararConfirmacao();
            SistemaAudio.Tocar("aviao_drop", transform.position);
        }

        private void PosicionarNoCirculo(float dt)
        {
            anguloCirculo += velocidade / raioCirculo * dt;
            Vector3 radial = new Vector3(Mathf.Cos(anguloCirculo), 0f, Mathf.Sin(anguloCirculo));
            transform.position = centroCirculo + radial * raioCirculo;
            direcao = new Vector3(-radial.z, 0f, radial.x); // tangente (sentido anti-horário visto de cima)
        }

        /// <summary>Começa o voo cruzando perto do <paramref name="pontoMaisPerto"/> na direção dada.</summary>
        public void Iniciar(Vector3 pontoMaisPerto, Vector3 direcaoVoo, float altura)
        {
            circulando = false; // pode estar voltando do pool depois da passagem do final
            tempoCirculo = 0f;
            direcaoVoo.y = 0f;
            direcao = direcaoVoo.sqrMagnitude > 1e-4f ? direcaoVoo.normalized : Vector3.forward;
            pontoRota = new Vector3(pontoMaisPerto.x, altura, pontoMaisPerto.z);
            transform.position = pontoRota - direcao * (percurso * 0.5f);
            transform.rotation = Quaternion.LookRotation(direcao, Vector3.up);
            distanciaPercorrida = 0f;
            soltou = false;
            balancar = 0f;
            DesligarClarao();
            SistemaAudio.Tocar("aviao_motor_longe", transform.position);
        }

        /// <summary>O avião viu o sinal: balança as asas + clarão de confirmação (o drop é pedido pelo diretor).</summary>
        public bool VerSinal()
        {
            if (soltou) return false;
            soltou = true;
            DispararConfirmacao();
            SistemaAudio.Tocar("aviao_drop", transform.position);
            return true;
        }

        private void DispararConfirmacao()
        {
            balancar = DuracaoBalanco;
            claraoRestante = DuracaoClarao;
            if (claraoTransform != null)
            {
                claraoTransform.gameObject.SetActive(true);
                AtualizarClarao(0f);
            }
        }

        private void DesligarClarao()
        {
            claraoRestante = 0f;
            if (claraoTransform != null && claraoTransform.gameObject.activeSelf)
                claraoTransform.gameObject.SetActive(false);
        }

        private void Awake()
        {
            var lista = new System.Collections.Generic.List<Transform>(4);
            foreach (Transform filho in GetComponentsInChildren<Transform>(true))
                if (filho.name.StartsWith("Helice")) lista.Add(filho);
            helices = lista.ToArray();

            CriarClaraoConfirmacao();
        }

        private void CriarClaraoConfirmacao()
        {
            blocoClarao = new MaterialPropertyBlock();
            var obj = new GameObject("ClaraoConfirmacao");
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = new Vector3(0f, -0.6f, 0.8f);
            obj.AddComponent<MeshFilter>().sharedMesh = RecursosEfeitos.MalhaQuadBillboard();
            claraoRenderer = obj.AddComponent<MeshRenderer>();
            RecursosEfeitos.ConfigurarRendererBarato(claraoRenderer, RecursosEfeitos.ObterMaterialParticulaAditiva());
            claraoTransform = obj.transform;
            obj.SetActive(false);
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;
        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            DesligarClarao();
        }
        private void AoRecentrar(Vector3 deslocamento)
        {
            pontoRota += deslocamento;
            centroCirculo += deslocamento;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (circulando)
            {
                tempoCirculo += dt;
                PosicionarNoCirculo(dt);
            }
            else
            {
                float passo = velocidade * dt;
                transform.position += direcao * passo;
                distanciaPercorrida += passo;
            }
            for (int i = 0; i < helices.Length; i++) helices[i].Rotate(0f, 0f, 1800f * dt, Space.Self);

            float rolagem = circulando ? 10f : 0f;
            if (balancar > 0f)
            {
                balancar = Mathf.Max(0f, balancar - dt);
                float progresso = 1f - balancar / DuracaoBalanco; // 0..1
                float envelope = Mathf.Sin(progresso * Mathf.PI);
                rolagem += Mathf.Sin(progresso * Mathf.PI * 4f) * 34f * envelope;
            }
            transform.rotation = Quaternion.LookRotation(direcao, Vector3.up) * Quaternion.Euler(0f, 0f, rolagem);

            if (claraoRestante > 0f)
                AtualizarClarao(dt);
        }

        private void AtualizarClarao(float dt)
        {
            claraoRestante = Mathf.Max(0f, claraoRestante - dt);
            if (claraoRestante <= 0f)
            {
                DesligarClarao();
                return;
            }

            float decorrido = DuracaoClarao - claraoRestante;
            // Dois piscos fortes de confirmação (0,00..0,44 s e 0,56..1,10 s), legíveis a 105 m no celular.
            float pulso1 = AvaliarPulso(decorrido, 0.00f, 0.44f);
            float pulso2 = AvaliarPulso(decorrido, 0.56f, 0.54f);
            float forca = Mathf.Max(pulso1, pulso2);

            if (claraoTransform != null)
            {
                Camera cam = RecursosEfeitos.ObterCameraPrincipal();
                if (cam != null) claraoTransform.rotation = cam.transform.rotation;
                float escala = Mathf.Lerp(2.4f, 11.5f, forca);
                claraoTransform.localScale = new Vector3(escala, escala, 1f);
            }

            if (claraoRenderer != null && blocoClarao != null)
            {
                Color cor = CorClarao;
                cor.a = forca;
                blocoClarao.Clear();
                blocoClarao.SetColor(RecursosEfeitos.IdBaseColor, cor);
                blocoClarao.SetColor(RecursosEfeitos.IdColor, cor);
                claraoRenderer.SetPropertyBlock(blocoClarao);
            }
        }

        private static float AvaliarPulso(float t, float inicio, float duracao)
        {
            if (t < inicio || t > inicio + duracao) return 0f;
            float u = (t - inicio) / duracao;
            float s = Mathf.Sin(u * Mathf.PI);
            return s * s;
        }
    }
}
