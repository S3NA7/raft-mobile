using Jogo.Core;
using UnityEngine;

namespace Jogo.Combate
{
    public sealed class EfeitoImpacto : MonoBehaviour
    {
        [SerializeField] private ParticleSystem particulas;
        private PoolObjetos pool;
        private float restante;
        private void Awake()
        {
            if (particulas == null) particulas = GetComponent<ParticleSystem>();
            if (particulas == null) return;
            var config = ConfiguracaoCombate.Atual;
            if (config == null) return;
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var principal = particulas.main;
            principal.loop = false;
            principal.playOnAwake = false;
            principal.maxParticles = Mathf.Clamp(Mathf.Max(config.particulasImpacto, config.particulasImpactoForte), 1, 16);
            principal.startLifetime = config.vidaParticulaImpacto;
            principal.startSize = config.tamanhoParticulaImpacto;
            // Emissão manual evita repetir o burst do prefab ao reutilizar o objeto.
            var emissao = particulas.emission;
            emissao.enabled = false;
        }
        public void Emitir(PoolObjetos dono, Vector3 ponto, bool forte = false, Vector3 direcao = default)
        {
            var config = ConfiguracaoCombate.Atual;
            pool = dono;
            transform.position = ponto - direcao.normalized * (config != null ? config.tamanhoParticulaImpacto : 0f);
            if (particulas == null) { pool.Devolver("impacto", gameObject); return; }
            particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particulas.Play(true);
            int quantidade = config != null ? (forte ? config.particulasImpactoForte : config.particulasImpacto) : 6;
            particulas.Emit(Mathf.Clamp(quantidade, 1, particulas.main.maxParticles));
            restante = particulas.main.startLifetime.constantMax;
        }
        private void Update()
        {
            if (pool == null) return;
            restante -= Time.deltaTime;
            if (restante <= 0f) pool.Devolver("impacto", gameObject);
        }
        private void OnDisable()
        {
            pool = null;
            restante = 0f;
            if (particulas != null) particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
