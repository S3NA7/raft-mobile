using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// A6: duas malhas com 13 ossos cada, sem Animator. A palma segue o encaixe
    /// Mao; o cotovelo é resolvido geometricamente e os dedos fecham a pega.
    /// Toda busca e criação de cache acontece uma vez, na preparação.
    /// </summary>
    public sealed class BracosPrimeiraPessoa : MonoBehaviour
    {
        private sealed class Braco
        {
            public Transform ombro, cotovelo, punho;
            public SkinnedMeshRenderer desenho;
            public Quaternion giroOmbro, giroCotovelo, giroPunho;
            public Vector3 eixoOmbro, eixoCotovelo, punhoModelo, direcaoMao;
            public float comprimentoBraco, comprimentoAntebraco;
            public readonly Transform[] dedos = new Transform[10];
            public readonly Quaternion[] girosDedos = new Quaternion[10];
            public readonly Vector3[] eixosDedos = new Vector3[10];
            public readonly Quaternion[] polegarFechado = new Quaternion[2];
        }

        private Braco direito, esquerdo;
        private Transform cameraJogador;
        private Transform encaixe;
        private bool preparado;
        private float fechamento = 1f;
        // Polegar segurando, no espaço do modelo (mão direita; a esquerda é espelhada em X). O cabo passa pela origem,
        // ao longo de X, e o polegar dá a volta nele ao lado do indicador. Antes, ele girava com o sinal do modelo do
        // Blender, mas a importação do FBX inverte o X: em vez de fechar, o polegar abria e apontava para cima.
        private static readonly Vector3 JuntaPolegarFechado = new Vector3(.044f, -.007f, -.045f);
        private static readonly Vector3 PontaPolegarFechado = new Vector3(.050f, -.026f, -.012f);
        private static readonly Vector3 PontaPolegarAberto = new Vector3(.075f, .015f, .005f);
        /// <summary>Quanto o punho pode dobrar no nado, em graus.</summary>
        private const float DobraNado = 28f;
        private static readonly Quaternion GiroPega = Quaternion.LookRotation(Vector3.left, Vector3.back);
        // Mesma orientação dos modelos existentes em FabricaVisual; a pega permanece em (0,0,0).
        private static readonly Quaternion GiroFerramenta = Quaternion.Euler(-15f, 30f, -10f);

        public bool Preparar(Transform mao)
        {
            if (preparado) return true;
            encaixe = mao;
            cameraJogador = mao != null ? mao.parent : null;
            if (cameraJogador == null) return false;
            Transform[] ossos = GetComponentsInChildren<Transform>(true);
            SkinnedMeshRenderer[] desenhos = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            direito = LerBraco("D_", ossos, desenhos);
            esquerdo = LerBraco("E_", ossos, desenhos);
            preparado = direito != null && esquerdo != null;
            if (!preparado)
            {
                Debug.LogError("[Braços] Prefab incompleto. Rode MontarPersonagens.MontarBracos e remonte a cena.", this);
                return false;
            }
            Restaurar();
            return true;
        }

        private Braco LerBraco(string prefixo, Transform[] ossos, SkinnedMeshRenderer[] desenhos)
        {
            var b = new Braco();
            b.ombro = Procurar(ossos, prefixo + "Ombro");
            b.cotovelo = Procurar(ossos, prefixo + "Cotovelo");
            b.punho = Procurar(ossos, prefixo + "Punho");
            for (int i = 0; i < desenhos.Length; i++)
                if (desenhos[i].name == prefixo + "Malha") b.desenho = desenhos[i];
            if (b.ombro == null || b.cotovelo == null || b.punho == null || b.desenho == null) return null;
            b.giroOmbro = Quaternion.Inverse(transform.rotation) * b.ombro.rotation;
            b.giroCotovelo = Quaternion.Inverse(transform.rotation) * b.cotovelo.rotation;
            b.giroPunho = Quaternion.Inverse(transform.rotation) * b.punho.rotation;
            b.eixoOmbro = b.ombro.InverseTransformDirection(b.cotovelo.position - b.ombro.position).normalized;
            b.eixoCotovelo = b.cotovelo.InverseTransformDirection(b.punho.position - b.cotovelo.position).normalized;
            b.comprimentoBraco = Vector3.Distance(b.ombro.position, b.cotovelo.position);
            b.comprimentoAntebraco = Vector3.Distance(b.cotovelo.position, b.punho.position);
            b.punhoModelo = transform.InverseTransformPoint(b.punho.position);
            for (int i = 0; i < 10; i++)
            {
                string nome = i < 8 ? "Dedo" + (i / 2) : "Polegar";
                if ((i & 1) != 0) nome += "Ponta";
                Transform dedo = Procurar(ossos, prefixo + nome);
                if (dedo == null) return null;
                b.dedos[i] = dedo;
                b.girosDedos[i] = dedo.localRotation;
                b.eixosDedos[i] = dedo.InverseTransformDirection(transform.right);
                if (i < 8 && (i & 1) == 0) b.direcaoMao += transform.InverseTransformPoint(dedo.position) * .25f;
            }
            b.direcaoMao -= b.punhoModelo;
            PrepararPolegar(b);
            return b;
        }

        /// <summary>Giros dos dois ossos do polegar que levam a junta e a ponta até o cabo.</summary>
        private void PrepararPolegar(Braco b)
        {
            Transform primeiro = b.dedos[8], ponta = b.dedos[9];
            Quaternion paraModelo = Quaternion.Inverse(transform.rotation);
            Vector3 raiz = transform.InverseTransformPoint(primeiro.position);
            Vector3 junta = transform.InverseTransformPoint(ponta.position);
            var espelho = new Vector3(raiz.x < 0f ? -1f : 1f, 1f, 1f);
            Quaternion giro = Quaternion.FromToRotation(junta - raiz, Vector3.Scale(JuntaPolegarFechado, espelho) - raiz);
            Quaternion fechado = giro * (paraModelo * primeiro.rotation);
            Vector3 juntaNova = raiz + giro * (junta - raiz);
            Quaternion giroPonta = Quaternion.FromToRotation(Vector3.Scale(PontaPolegarAberto, espelho) - junta,
                Vector3.Scale(PontaPolegarFechado, espelho) - juntaNova);
            b.polegarFechado[0] = Quaternion.Inverse(paraModelo * primeiro.parent.rotation) * fechado;
            b.polegarFechado[1] = Quaternion.Inverse(fechado) * (giroPonta * (paraModelo * ponta.rotation));
        }

        private static Transform Procurar(Transform[] ossos, string nome)
        {
            for (int i = 0; i < ossos.Length; i++) if (ossos[i].name == nome) return ossos[i];
            return null;
        }

        public void Restaurar()
        {
            if (!preparado) return;
            esquerdo.desenho.enabled = false;
            AplicarPose(direito, 1f, encaixe.position,
                encaixe.rotation * GiroFerramenta * GiroPega, fechamento);
        }

        /// <summary>Chamado por AnimacaoMao após atualizar o encaixe, antes dos projéteis.</summary>
        public void Atualizar(float dt, float pesoNado, float fase, float intensidade,
            float imersao, float flutuacao, float fecharDedos)
        {
            if (!preparado) return;
            fechamento = Mathf.MoveTowards(fechamento, Mathf.Clamp01(fecharDedos), dt * 9f);
            bool mostrarEsquerdo = pesoNado > 0.001f;
            if (esquerdo.desenho.enabled != mostrarEsquerdo) esquerdo.desenho.enabled = mostrarEsquerdo;
            AnimarBraco(direito, 1f, fase, pesoNado, intensidade, imersao, flutuacao);
            if (mostrarEsquerdo)
                AnimarBraco(esquerdo, -1f, Mathf.Repeat(fase + 0.5f, 1f), pesoNado, intensidade, imersao, flutuacao);
        }

        private void AnimarBraco(Braco b, float lado, float fase, float peso,
            float intensidade, float imersao, float flutuacao)
        {
            Vector3 recolhida = Vector3.zero;
            recolhida.Set(.36f, -.13f, .37f);
            Vector3 esticada = Vector3.zero;
            esticada.Set(.19f, .035f, .57f);
            Vector3 puxada = Vector3.zero;
            puxada.Set(.40f, -.24f, .30f);
            Vector3 palma;
            if (fase < .28f) palma = Vector3.Lerp(recolhida, esticada, Suave(fase / .28f));
            else if (fase < .72f) palma = Vector3.Lerp(esticada, puxada, Suave((fase - .28f) / .44f));
            else palma = Vector3.Lerp(puxada, recolhida, Suave((fase - .72f) / .28f));
            float onda = Mathf.Sin(flutuacao + (lado < 0f ? .7f : 0f));
            Vector3 calma = Vector3.zero;
            calma.Set(.30f, -.012f + onda * .014f, .49f);
            palma = Vector3.Lerp(calma, palma, intensidade);
            palma.x *= lado;
            palma.y -= imersao * .07f;
            Vector3 repousoEsquerdo = Vector3.zero;
            repousoEsquerdo.Set(-.42f, -.55f, .25f);
            Vector3 origem = lado > 0f ? encaixe.position : cameraJogador.TransformPoint(repousoEsquerdo);
            Quaternion giroOrigem = lado > 0f ? encaixe.rotation * GiroFerramenta * GiroPega : cameraJogador.rotation;
            float puxadaAtual = SensacaoCamera.PulsoPuxada(fase) * intensidade;
            Quaternion giroNado = cameraJogador.rotation * Quaternion.Euler(
                8f + puxadaAtual * 40f, lado * (-8f - puxadaAtual * 15f), lado * (-8f + puxadaAtual * 18f));
            AplicarPose(b, lado, Vector3.Lerp(origem, cameraJogador.TransformPoint(palma), peso),
                Quaternion.Slerp(giroOrigem, giroNado, peso), Mathf.Lerp(fechamento, .08f + puxadaAtual * .16f, peso),
                Mathf.Lerp(180f, DobraNado, peso));
        }

        /// <summary>
        /// Segurando um item, quem manda na mão é o cabo (sem limite de dobra). No nado, a mão acompanha o antebraço:
        /// ele muda quando a mão gira, por isso a conta é repetida algumas vezes com a palma no mesmo lugar.
        /// </summary>
        private void AplicarPose(Braco b, float lado, Vector3 palma, Quaternion orientacao, float pega, float dobraMaxima = 180f)
        {
            if (dobraMaxima < 179f)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 punho = palma + orientacao * b.punhoModelo;
                    ResolverBraco(b, lado, punho, out _, out Vector3 cotovelo);
                    Vector3 antebraco = (punho - cotovelo).normalized;
                    Vector3 mao = (orientacao * b.direcaoMao).normalized;
                    if (Vector3.Angle(antebraco, mao) <= dobraMaxima) break;
                    Vector3 limite = Vector3.RotateTowards(antebraco, mao, dobraMaxima * Mathf.Deg2Rad, 0f);
                    orientacao = Quaternion.FromToRotation(mao, limite) * orientacao;
                }
            }
            Vector3 posPunho = palma + orientacao * b.punhoModelo;
            ResolverBraco(b, lado, posPunho, out Vector3 posOmbro, out Vector3 posCotovelo);
            b.ombro.SetPositionAndRotation(posOmbro, transform.rotation * b.giroOmbro);
            b.ombro.rotation = Quaternion.FromToRotation(b.ombro.TransformDirection(b.eixoOmbro), posCotovelo - posOmbro) * b.ombro.rotation;
            b.cotovelo.rotation = transform.rotation * b.giroCotovelo;
            b.cotovelo.rotation = Quaternion.FromToRotation(b.cotovelo.TransformDirection(b.eixoCotovelo), posPunho - b.cotovelo.position) * b.cotovelo.rotation;
            b.punho.rotation = orientacao * b.giroPunho;
            for (int i = 0; i < 8; i++)
            {
                float angulo = (i & 1) == 0 ? 68f : 82f;
                b.dedos[i].localRotation = b.girosDedos[i] * Quaternion.AngleAxis(angulo * pega, b.eixosDedos[i]);
            }
            for (int i = 8; i < 10; i++)
                b.dedos[i].localRotation = Quaternion.Slerp(b.girosDedos[i], b.polegarFechado[i - 8], pega);
        }

        /// <summary>Ombro e cotovelo para a mão chegar ao punho pedido.</summary>
        private void ResolverBraco(Braco b, float lado, Vector3 posPunho, out Vector3 posOmbro, out Vector3 posCotovelo)
        {
            posOmbro = Vector3.zero;
            posOmbro.Set(lado * .25f, -.28f, -.08f);
            posOmbro = cameraJogador.TransformPoint(posOmbro);
            Vector3 direcao = posPunho - posOmbro;
            float distancia = Mathf.Max(.001f, direcao.magnitude);
            direcao /= distancia;
            float alcance = b.comprimentoBraco + b.comprimentoAntebraco - .002f;
            // A mão nunca sai do cabo. Em golpes muito longos, o ombro acompanha a extensão.
            if (distancia > alcance)
            {
                posOmbro += direcao * (distancia - alcance);
                distancia = alcance;
            }
            distancia = Mathf.Max(distancia, Mathf.Abs(b.comprimentoBraco - b.comprimentoAntebraco) + .002f);
            float aoLongo = (b.comprimentoBraco * b.comprimentoBraco
                - b.comprimentoAntebraco * b.comprimentoAntebraco + distancia * distancia) / (2f * distancia);
            float altura = Mathf.Sqrt(Mathf.Max(0f, b.comprimentoBraco * b.comprimentoBraco - aoLongo * aoLongo));
            Vector3 polo = cameraJogador.right * lado * .7f - cameraJogador.up;
            polo = Vector3.ProjectOnPlane(polo, direcao).normalized;
            posCotovelo = posOmbro + direcao * aoLongo + polo * altura;
        }

        private static float Suave(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }
    }
}
