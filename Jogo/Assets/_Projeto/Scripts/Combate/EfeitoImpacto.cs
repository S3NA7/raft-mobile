using Jogo.Core;
using UnityEngine;

namespace Jogo.Combate
{
    public sealed class EfeitoImpacto : MonoBehaviour
    {
        [SerializeField] private ParticleSystem particulas;
        private PoolObjetos pool;
        private float restante;
        public void Emitir(PoolObjetos dono, Vector3 ponto)
        {
            pool = dono; transform.position = ponto;
            if (particulas == null) { pool.Devolver("impacto", gameObject); return; }
            particulas.Clear(true); particulas.Play(true);
            restante = particulas.main.duration + particulas.main.startLifetime.constantMax;
        }
        private void Update()
        {
            if (pool == null) return;
            restante -= Time.deltaTime;
            if (restante <= 0f) pool.Devolver("impacto", gameObject);
        }
    }
}
