using Jogo.Audio;
using Jogo.Core;
using Jogo.Interacao;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Baú, barril ou caixote saqueável no convés do navio pirata (E9, GDD 11.6).
    /// Implementa <see cref="IInteragivel"/> com rótulo "Saquear", anima a tampa (quando houver) e
    /// delega a entrega do loot e do blueprint ao <see cref="NavioPirata"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ContainerSaqueNavio : MonoBehaviour, IInteragivel
    {
        private const float AnguloTampaAberta = -75f;
        private const float VelocidadeTampa = 220f;

        [SerializeField] private string idContainer = "bau";
        [SerializeField] private bool ehBauPrincipal;
        [SerializeField] private Transform tampa;

        private NavioPirata navio;
        private bool saqueado;
        private bool animandoTampa;
        private float anguloAtual;

        public string IdContainer => idContainer;
        public bool EhBauPrincipal => ehBauPrincipal;
        public bool Saqueado => saqueado;
        public int Prioridade => 35;

        public void ConfigurarPrefab(string id, bool principal, Transform tampaBau = null)
        {
            idContainer = id;
            ehBauPrincipal = principal;
            tampa = tampaBau;
        }

        public void Inicializar(NavioPirata dono, bool jaSaqueado)
        {
            navio = dono;
            saqueado = jaSaqueado;
            animandoTampa = false;
            anguloAtual = jaSaqueado ? AnguloTampaAberta : 0f;
            if (tampa != null) tampa.localRotation = Quaternion.Euler(anguloAtual, 0f, 0f);
        }

        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable() => RegistroInteracao.RemoverCone(this);

        private void Update()
        {
            if (!animandoTampa || tampa == null) return;
            anguloAtual = Mathf.MoveTowards(anguloAtual, AnguloTampaAberta, VelocidadeTampa * Time.deltaTime);
            tampa.localRotation = Quaternion.Euler(anguloAtual, 0f, 0f);
            if (Mathf.Abs(anguloAtual - AnguloTampaAberta) <= 0.25f)
                animandoTampa = false;
        }

        public bool PodeInteragir(in ContextoInteracao contexto) =>
            !saqueado && navio != null && navio.PodeSaquear;

        public string Rotulo(in ContextoInteracao contexto) => Textos.T("pirata.abrir_saque");

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (saqueado || navio == null || !navio.PodeSaquear) return ResultadoInteracao.Indisponivel;

            saqueado = true;
            if (tampa != null) animandoTampa = true;
            SistemaAudio.Tocar("bau_abre", transform.position);
            navio.AoSaquearContainer(this, contexto.capacidades);
            return ResultadoInteracao.Concluida;
        }
    }
}
