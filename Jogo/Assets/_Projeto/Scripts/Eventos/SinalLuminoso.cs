using Jogo.Audio;
using UnityEngine;

namespace Jogo.Eventos
{
    /// <summary>O sinal brilhante voando: sobe rápido, freia e some em ~3 s (rastro no prefab).</summary>
    public class SinalLuminoso : MonoBehaviour
    {
        [SerializeField] private float velocidadeInicial = 38f;
        [SerializeField] private float duracao = 3.2f;
        private Vector3 velocidade;
        private float vida;

        // Não guarda pontos mundiais: a raiz e o histórico do TrailRenderer são movidos
        // pela OrigemFlutuante. Velocidade é um vetor e não recebe o deslocamento da origem.

        public void Lancar(Vector3 direcao)
        {
            velocidade = direcao.normalized * velocidadeInicial;
            vida = duracao;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            velocidade += Physics.gravity * 0.25f * dt;
            transform.position += velocidade * dt;
            vida -= dt;
            if (vida <= 0f)
            {
                SistemaAudio.Tocar("sinalizador_estouro", transform.position);
                Destroy(gameObject);
            }
        }
    }
}
