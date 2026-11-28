using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>
    /// Caixa de suprimentos da E7 (GDD 12.3): cai de paraquedas balançando (cinemático), boia na água com a
    /// mesma conta de ondas (Ondas.AlturaEm), o paraquedas murcha e some, e o jogador abre com o Usar
    /// (nadando perto ou da borda). Some sozinha depois de 8 minutos sem ninguém pegar.
    /// </summary>
    public class SupplyDrop : MonoBehaviour, IInteragivel
    {
        [SerializeField] private float velocidadeQueda = 4f;
        [SerializeField] private float tempoNaAguaMaximo = 480f;
        [SerializeField] private Transform paraquedas;
        [SerializeField] private Transform paraquedasMurcho;

        private readonly List<PilhaItem> loot = new List<PilhaItem>(6);
        private bool naAgua;
        private float relogioAgua;
        private float relogioMurcho;
        private float fase;
        private float rumo;
        private bool encerrado;
        private PoolObjetos pool;
        private string chavePool;

        public int Tier { get; private set; }
        public bool Ativo => isActiveAndEnabled;
        public float TempoRestante => naAgua ? Mathf.Max(0f, tempoNaAguaMaximo - relogioAgua) : tempoNaAguaMaximo;
        public IReadOnlyList<PilhaItem> Loot => loot;
        public int Prioridade => 30;

        /// <summary>Some do mundo (pego ou expirado).</summary>
        public event System.Action<SupplyDrop> Terminou;

        public void VincularPool(PoolObjetos dono, string chave)
        {
            pool = dono;
            chavePool = chave;
            pool.Registrar(chave, gameObject);
        }

        public void Configurar(int tier, IReadOnlyList<PilhaItem> itens, bool jaNaAgua, float tempoRestante)
        {
            Tier = tier;
            loot.Clear();
            for (int i = 0; i < itens.Count; i++) loot.Add(itens[i]);
            naAgua = jaNaAgua;
            relogioAgua = jaNaAgua ? Mathf.Max(0f, tempoNaAguaMaximo - tempoRestante) : 0f;
            relogioMurcho = 0f;
            if (paraquedas != null) paraquedas.gameObject.SetActive(!jaNaAgua);
            if (paraquedasMurcho != null) paraquedasMurcho.gameObject.SetActive(false);
            fase = Random.value * 10f;
            rumo = transform.eulerAngles.y;
            encerrado = false;
        }

        private void OnEnable() => RegistroInteracao.RegistrarCone(this, transform);
        private void OnDisable()
        {
            RegistroInteracao.RemoverCone(this);
            // Também avisa o diretor se outro sistema desligar/destruir a caixa.
            NotificarFim();
        }

        // Só guarda velocidades, ângulos e tempos: a posição vem do Transform, deslocado pela origem.
        // Não somar Recentrou aqui, pois deslocaria a caixa duas vezes.

        private void Update()
        {
            float dt = Time.deltaTime;
            Ondas ondas = Ondas.Instancia;
            float agua = ondas != null ? ondas.AlturaEm(transform.position) : 0f;
            if (!naAgua)
            {
                fase += dt;
                Vector3 p = transform.position;
                p.y -= velocidadeQueda * dt;
                transform.position = p;
                transform.rotation = Quaternion.Euler(Mathf.Sin(fase * 1.3f) * 8f, rumo, Mathf.Cos(fase * 1.1f) * 8f);
                if (p.y <= agua)
                {
                    naAgua = true;
                    Respingos.Em(new Vector3(p.x, agua, p.z), 1.5f);
                    SistemaAudio.Tocar("drop_agua", p);
                    if (paraquedas != null) paraquedas.gameObject.SetActive(false);
                    if (paraquedasMurcho != null) paraquedasMurcho.gameObject.SetActive(true);
                    relogioMurcho = 3f;
                }
                return;
            }

            // Boiando: acompanha a onda (pivô na linha d'água) e volta a ficar nivelada.
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, rumo, 0f), 1f - Mathf.Exp(-3f * dt));
            Vector3 posicao = transform.position;
            posicao.y = Mathf.Lerp(posicao.y, agua, 1f - Mathf.Exp(-6f * dt));
            transform.position = posicao;
            if (relogioMurcho > 0f)
            {
                relogioMurcho -= dt;
                if (relogioMurcho <= 0f && paraquedasMurcho != null) paraquedasMurcho.gameObject.SetActive(false);
            }
            relogioAgua += dt;
            if (relogioAgua >= tempoNaAguaMaximo) Encerrar();
        }

        public bool PodeInteragir(in ContextoInteracao contexto) => !encerrado && naAgua && loot.Count > 0;

        public string Rotulo(in ContextoInteracao contexto) => Textos.T("evento.abrir_caixa");

        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (encerrado || !naAgua || loot.Count == 0) return ResultadoInteracao.Indisponivel;
            for (int i = 0; i < loot.Count; i++) contexto.capacidades.Dar(loot[i].id, loot[i].quantidade);
            loot.Clear();
            SistemaAudio.Tocar("bau_abre", transform.position);
            Encerrar();
            return ResultadoInteracao.Concluida;
        }

        private void Encerrar()
        {
            if (encerrado) return;
            try { NotificarFim(); }
            finally
            {
                if (pool != null) pool.Devolver(chavePool, gameObject);
                else Destroy(gameObject);
            }
        }

        private void NotificarFim()
        {
            if (encerrado) return;
            encerrado = true;
            loot.Clear();
            var avisar = Terminou;
            Terminou = null; // não retém o diretor da utilização anterior no pool
            avisar?.Invoke(this);
        }
    }
}
