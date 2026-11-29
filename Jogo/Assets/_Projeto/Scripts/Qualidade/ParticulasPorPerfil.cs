using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// M5-02: corta a emissão e o máximo de partículas pela metade nos perfis Médio e Baixo (overdraw de transparência
    /// é o maior gasto de GPU no celular em tempestade + fumaça). Guarda os valores originais de cada ParticleSystem na
    /// primeira vez e reaplica quando o perfil muda — nunca acumula. É posto pelo GerenciadorQualidade na cena e em cada
    /// cena aditiva carregada (ilhas), e pelo PoolObjetos em cada instância nova (efeitos que nascem depois).
    /// Sem alocação por quadro: só age ao ligar o objeto e ao trocar de perfil.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParticulasPorPerfil : MonoBehaviour
    {
        private static readonly List<ParticulasPorPerfil> ativos = new List<ParticulasPorPerfil>(64);

        /// <summary>1 no Alto, 0,5 no Médio e no Baixo.</summary>
        public static float Fator { get; private set; } = 1f;

        private ParticleSystem sistema;
        private float taxaBase;
        private float taxaDistanciaBase;
        private int maximoBase;
        private bool lido;

        private void Awake() => Ler();

        private void OnEnable()
        {
            ativos.Add(this);
            Aplicar();
        }

        private void OnDisable() => ativos.Remove(this);

        private void Ler()
        {
            if (lido) return;
            if (!TryGetComponent(out sistema)) return;
            ParticleSystem.EmissionModule emissao = sistema.emission;
            taxaBase = emissao.rateOverTimeMultiplier;
            taxaDistanciaBase = emissao.rateOverDistanceMultiplier;
            maximoBase = sistema.main.maxParticles;
            lido = true;
        }

        private void Aplicar()
        {
            Ler();
            if (!lido) return;
            ParticleSystem.EmissionModule emissao = sistema.emission;
            emissao.rateOverTimeMultiplier = taxaBase * Fator;
            emissao.rateOverDistanceMultiplier = taxaDistanciaBase * Fator;
            ParticleSystem.MainModule principal = sistema.main;
            principal.maxParticles = Mathf.Max(1, Mathf.CeilToInt(maximoBase * Fator));
        }

        public static void DefinirFator(float fator)
        {
            fator = Mathf.Clamp(fator, 0.1f, 1f);
            if (Mathf.Approximately(fator, Fator)) return;
            Fator = fator;
            for (int i = 0; i < ativos.Count; i++) ativos[i].Aplicar();
        }

        /// <summary>Põe o componente em todo ParticleSystem do objeto (instância nova de pool).</summary>
        public static void Cobrir(GameObject raiz)
        {
            if (raiz == null) return;
            foreach (ParticleSystem ps in raiz.GetComponentsInChildren<ParticleSystem>(true))
                if (!ps.TryGetComponent(out ParticulasPorPerfil _)) ps.gameObject.AddComponent<ParticulasPorPerfil>();
        }

        /// <summary>Põe o componente em todo ParticleSystem das cenas carregadas (início e cena aditiva nova).</summary>
        public static void CobrirCena()
        {
            foreach (ParticleSystem ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!ps.TryGetComponent(out ParticulasPorPerfil _)) ps.gameObject.AddComponent<ParticulasPorPerfil>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Fator = 1f;
            ativos.Clear();
        }
    }
}
