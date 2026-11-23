using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Pirata
{
    /// <summary>
    /// Sincroniza visualmente os 3 discos rotativos na porta do Cofre do Capitão (<c>Cofre_Disco_1/2/3</c>)
    /// com as 3 alavancas nas ruínas (E10). Gira cada disco em Z local suavemente quando a alavanca
    /// correspondente muda e desliga o <c>Update</c> assim que termina (zero custo em repouso).
    /// </summary>
    [DefaultExecutionOrder(25)] // após ControladorPuzzle.Start() restaurar o estado salvo
    public class SincronizarDiscosCofre : MonoBehaviour
    {
        [SerializeField] private Gatilho[] alavancas = new Gatilho[3];
        [SerializeField] private Transform[] discos = new Transform[3];
        [SerializeField] private float anguloDesligado = -45f;
        [SerializeField] private float anguloLigado = 45f;
        [SerializeField] private float velocidadeGraus = 240f;

        private readonly float[] angulosAtuais = new float[3];
        private readonly float[] angulosAlvo = new float[3];

        private void Awake()
        {
            enabled = false;
        }

        private void OnEnable()
        {
            if (alavancas == null) return;
            for (int i = 0; i < alavancas.Length; i++)
            {
                if (alavancas[i] != null) alavancas[i].Mudou += AoMudarAlavanca;
            }
        }

        private void Start()
        {
            SincronizarImediato();
        }

        private void OnDisable()
        {
            if (alavancas == null) return;
            for (int i = 0; i < alavancas.Length; i++)
            {
                if (alavancas[i] != null) alavancas[i].Mudou -= AoMudarAlavanca;
            }
        }

        private void SincronizarImediato()
        {
            int n = ContagemValida();
            for (int i = 0; i < n; i++)
            {
                float alvo = alavancas[i] != null && alavancas[i].Valor != 0 ? anguloLigado : anguloDesligado;
                angulosAtuais[i] = alvo;
                angulosAlvo[i] = alvo;
                if (discos[i] != null) discos[i].localRotation = Quaternion.Euler(0f, 0f, alvo);
            }
            enabled = false;
        }

        private void AoMudarAlavanca(Gatilho gatilho, int novoValor)
        {
            int n = ContagemValida();
            for (int i = 0; i < n; i++)
            {
                if (alavancas[i] != gatilho) continue;
                angulosAlvo[i] = novoValor != 0 ? anguloLigado : anguloDesligado;
                enabled = true;
                break;
            }
        }

        private void Update()
        {
            int n = ContagemValida();
            bool aindaMovendo = false;
            float passo = Mathf.Max(15f, velocidadeGraus) * Time.deltaTime;

            for (int i = 0; i < n; i++)
            {
                if (discos[i] == null) continue;
                float atual = Mathf.MoveTowards(angulosAtuais[i], angulosAlvo[i], passo);
                angulosAtuais[i] = atual;
                discos[i].localRotation = Quaternion.Euler(0f, 0f, atual);
                if (Mathf.Abs(atual - angulosAlvo[i]) > 0.1f) aindaMovendo = true;
            }

            if (!aindaMovendo) enabled = false;
        }

        private int ContagemValida()
        {
            if (alavancas == null || discos == null) return 0;
            return Mathf.Min(3, Mathf.Min(alavancas.Length, discos.Length));
        }
    }
}
