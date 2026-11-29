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
            public Vector3 eixoOmbro, eixoCotovelo, punhoModelo;
            public float comprimentoBraco, comprimentoAntebraco;
            public readonly Transform[] dedos = new Transform[10];
            public readonly Quaternion[] girosDedos = new Quaternion[10];
            public readonly Vector3[] eixosDedos = new Vector3[10];
            public readonly Vector3[] eixosOposicao = new Vector3[2];
        }

        private Braco direito, esquerdo;
        private Transform cameraJogador;
        private Transform encaixe;
        private bool preparado;
        private float fechamento = 1f;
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
                if (i >= 8) b.eixosOposicao[i - 8] = dedo.InverseTransformDirection(transform.up);
            }
            return b;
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
                Quaternion.Slerp(giroOrigem, giroNado, peso), Mathf.Lerp(fechamento, .08f + puxadaAtual * .16f, peso));
        }

        private void AplicarPose(Braco b, float lado, Vector3 palma, Quaternion orientacao, float pega)
        {
            Vector3 posOmbro = Vector3.zero;
            posOmbro.Set(lado * .25f, -.28f, -.08f);
            posOmbro = cameraJogador.TransformPoint(posOmbro);
            Vector3 posPunho = palma + orientacao * b.punhoModelo;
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
            Vector3 posCotovelo = posOmbro + direcao * aoLongo + polo * altura;
            b.ombro.SetPositionAndRotation(posOmbro, transform.rotation * b.giroOmbro);
            b.ombro.rotation = Quaternion.FromToRotation(b.ombro.TransformDirection(b.eixoOmbro), posCotovelo - posOmbro) * b.ombro.rotation;
            b.cotovelo.rotation = transform.rotation * b.giroCotovelo;
            b.cotovelo.rotation = Quaternion.FromToRotation(b.cotovelo.TransformDirection(b.eixoCotovelo), posPunho - b.cotovelo.position) * b.cotovelo.rotation;
            b.punho.rotation = orientacao * b.giroPunho;
            for (int i = 0; i < 10; i++)
            {
                float angulo = i < 8 ? ((i & 1) == 0 ? 68f : 82f) : ((i & 1) == 0 ? 28f : 46f);
                b.dedos[i].localRotation = b.girosDedos[i] * Quaternion.AngleAxis(angulo * pega, b.eixosDedos[i]);
                if (i >= 8)
                    b.dedos[i].localRotation *= Quaternion.AngleAxis(lado * 40f * pega, b.eixosOposicao[i - 8]);
            }
        }

        private static float Suave(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }
    }
}
