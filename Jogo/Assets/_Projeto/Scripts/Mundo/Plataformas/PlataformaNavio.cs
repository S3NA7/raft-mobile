using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Convés de um barco como <see cref="IPlataforma"/> (E9). O piso é a TAMPA de caixas simples (BoxCollider
    /// desligado: só a forma é usada, por conta, sem física) e as amuradas são outras caixas. Pontos de subida
    /// (escada de corda) levam da água ao convés. Tudo em coordenadas locais do barco.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlataformaNavio : MonoBehaviour, IPlataforma
    {
        public const string Id = "navio";
        private const float Degrau = 0.45f;
        private const float RaioCorpo = 0.25f;

        [Tooltip("Caixas cuja face de cima é piso (convés, prancha). Podem ficar desligadas: só a forma conta.")]
        [SerializeField] private BoxCollider[] pisos = new BoxCollider[0];
        [Tooltip("Caixas que bloqueiam o passo (amuradas, mastro, cabine).")]
        [SerializeField] private BoxCollider[] paredes = new BoxCollider[0];
        [Tooltip("Topo de cada escada de corda; o jogador chega no convés um pouco para dentro (+Z local do ponto).")]
        [SerializeField] private Transform[] pontosSubida = new Transform[0];
        [SerializeField] private float alcanceSubida = 1.6f;
        [SerializeField] private int prioridade = 10;

        private Vector3 posicaoAnterior;
        private bool temAnterior;

        public string IdPlataforma => Id;
        public Transform Referencia => this != null ? transform : null;
        public int Prioridade => prioridade;
        public Vector3 Velocidade { get; private set; }

        /// <summary>Para o editor e os testes montarem o barco sem SerializedObject.</summary>
        public void Configurar(BoxCollider[] novosPisos, BoxCollider[] novasParedes, Transform[] novosPontos)
        {
            pisos = novosPisos ?? new BoxCollider[0];
            paredes = novasParedes ?? new BoxCollider[0];
            pontosSubida = novosPontos ?? new Transform[0];
        }

        private void OnEnable()
        {
            temAnterior = false;
            RegistroPlataformas.Registrar(this);
            OrigemFlutuante.Recentrou += AoRecentrar;
        }

        private void OnDisable()
        {
            RegistroPlataformas.Remover(this);
            OrigemFlutuante.Recentrou -= AoRecentrar;
        }

        private void LateUpdate()
        {
            // Velocidade real (o barco é movido por quem o controla); a OrigemFlutuante move tudo junto.
            float dt = Time.deltaTime;
            Vector3 agora = transform.position;
            if (temAnterior && dt > 1e-5f)
            {
                Vector3 v = (agora - posicaoAnterior) / dt;
                v.y = 0f;
                Velocidade = v.sqrMagnitude < 400f ? v : Vector3.zero; // pulo da origem flutuante não conta
            }
            posicaoAnterior = agora;
            temAnterior = true;
        }

        /// <summary>A OrigemFlutuante recentrou: o salto não é velocidade.</summary>
        private void AoRecentrar(Vector3 deslocamento) => posicaoAnterior += deslocamento;

        public bool PisoEm(Vector3 local, out float alturaLocal)
        {
            alturaLocal = float.MinValue;
            bool achou = false;
            Vector3 mundo = transform.TransformPoint(local);
            for (int i = 0; i < pisos.Length; i++)
            {
                BoxCollider caixa = pisos[i];
                if (caixa == null) continue;
                if (!TopoDaCaixa(caixa, mundo, 0f, out float topoLocal)) continue;
                if (topoLocal > local.y + Degrau) continue; // piso acima da cabeça (outro andar)
                if (topoLocal > alturaLocal) { alturaLocal = topoLocal; achou = true; }
            }
            if (!achou) alturaLocal = 0f;
            return achou;
        }

        public bool Bloqueia(Vector3 localAtual, Vector3 passo)
        {
            if (passo.sqrMagnitude < 1e-8f) return false;
            Vector3 destino = localAtual + passo + passo.normalized * RaioCorpo;
            Vector3 destinoMundo = transform.TransformPoint(destino);

            // Amurada/parede na altura do corpo.
            for (int i = 0; i < paredes.Length; i++)
            {
                BoxCollider caixa = paredes[i];
                if (caixa == null) continue;
                Vector3 c = caixa.transform.InverseTransformPoint(destinoMundo) - caixa.center;
                Vector3 meio = caixa.size * 0.5f;
                if (Mathf.Abs(c.x) > meio.x || Mathf.Abs(c.z) > meio.z) continue;
                // Pés abaixo do topo e cabeça acima da base: encosta.
                if (c.y < meio.y - 0.1f && c.y + 1.7f > -meio.y) return true;
            }

            if (!PisoEm(localAtual, out float pisoAqui)) return false;
            // Borda do convés: andando, não sai do piso (como se houvesse amurada em toda a volta — na proa e nos
            // cantos as caixas de amurada deixavam frestas; a ProvaNavio caiu andando em diagonal). Pulando por cima
            // (pés a 0,9 m+ do piso) ainda dá para sair para o mar.
            if (localAtual.y - pisoAqui < 0.9f && !PisoEm(destino, out _)) return true;
            // Degrau alto demais: uma tampa entre um degrau e 1,6 m acima dos pés (um teto mais alto não bloqueia).
            return HaTampaEntre(destinoMundo, localAtual.y + Degrau, localAtual.y + 1.6f);
        }

        public bool PontoDeSubida(Vector3 mundo, out Vector3 destinoMundo)
        {
            destinoMundo = default;
            float melhor = alcanceSubida * alcanceSubida;
            bool achou = false;
            for (int i = 0; i < pontosSubida.Length; i++)
            {
                Transform ponto = pontosSubida[i];
                if (ponto == null) continue;
                Vector3 d = ponto.position - mundo;
                float alturaAcima = d.y;
                d.y = 0f;
                if (d.sqrMagnitude > melhor || alturaAcima < -0.5f || alturaAcima > 4f) continue;
                melhor = d.sqrMagnitude;
                destinoMundo = ponto.position + ponto.forward * 0.6f + Vector3.up * 0.05f;
                achou = true;
            }
            return achou;
        }

        private bool HaTampaEntre(Vector3 mundo, float minimo, float maximo)
        {
            for (int i = 0; i < pisos.Length; i++)
            {
                if (pisos[i] == null || !TopoDaCaixa(pisos[i], mundo, 0f, out float t)) continue;
                if (t > minimo && t < maximo) return true;
            }
            return false;
        }

        /// <summary>Altura local (no espaço do barco) da tampa da caixa, se o ponto cai dentro dela em XZ.</summary>
        private bool TopoDaCaixa(BoxCollider caixa, Vector3 mundo, float margem, out float topoLocal)
        {
            topoLocal = 0f;
            Vector3 c = caixa.transform.InverseTransformPoint(mundo) - caixa.center;
            Vector3 meio = caixa.size * 0.5f;
            // Cruza a VERTICAL do barco (o "para cima" do convés) com a tampa da caixa. Numa caixa inclinada
            // (rampa) usar o X/Z do próprio ponto errava ~20 cm a 42° (ProvaNavio tier 2).
            Vector3 vertical = caixa.transform.InverseTransformDirection(transform.up);
            if (vertical.y < 0.2f) return false; // caixa deitada demais para servir de piso
            Vector3 q = c + vertical * ((meio.y - c.y) / vertical.y);
            if (Mathf.Abs(q.x) > meio.x + margem || Mathf.Abs(q.z) > meio.z + margem) return false;
            topoLocal = transform.InverseTransformPoint(caixa.transform.TransformPoint(caixa.center + q)).y;
            return true;
        }
    }
}
