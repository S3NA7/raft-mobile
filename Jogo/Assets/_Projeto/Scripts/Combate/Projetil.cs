using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>Projétil cinemático: varre todo o segmento, inclusive em tiros rápidos.</summary>
    public sealed class Projetil : MonoBehaviour
    {
        private Arma dona;
        private ArmaDefinicao definicao;
        private Transform ignorar;
        private Vector3 velocidade;
        private float restante, percorrido;
        private bool voando;
        public void Disparar(Arma arma, ArmaDefinicao dados, Vector3 origem, Vector3 impulso, Transform emissor)
        {
            dona = arma; definicao = dados; ignorar = emissor;
            velocidade = impulso; restante = dados.duracaoProjetil; percorrido = 0f; voando = true;
            transform.SetPositionAndRotation(origem, Quaternion.LookRotation(impulso.normalized));
        }
        private void FixedUpdate()
        {
            if (!voando || dona == null) return;
            float dt = Mathf.Min(Time.fixedDeltaTime, restante);
            Vector3 inicio = transform.position;
            BalisticaCombate.PassoBalistico(inicio, velocidade, definicao.gravidade, dt, out Vector3 fim, out Vector3 novaVelocidade);
            float passo = Vector3.Distance(inicio, fim);
            float disponivel = Mathf.Max(0f, definicao.alcance - percorrido);
            if (passo > disponivel && passo > 0f) fim = Vector3.Lerp(inicio, fim, disponivel / passo);
            if (dona.Consulta.PrimeiroAcerto(inicio, fim, ignorar, out var alvo, out Vector3 ponto))
            {
                dona.AplicarImpacto(alvo, definicao, ponto, velocidade.normalized);
                Devolver(); return;
            }
            percorrido += passo; restante -= dt; velocidade = novaVelocidade;
            transform.SetPositionAndRotation(fim, velocidade.sqrMagnitude > 0f ? Quaternion.LookRotation(velocidade) : transform.rotation);
            if (restante <= 0f || percorrido >= definicao.alcance) Devolver();
        }
        private void Devolver()
        { voando = false; dona.Devolver(definicao.itemId, gameObject); }
        private void OnDisable() { voando = false; ignorar = null; }
        // Não guarda posição mundial: a raiz ativa é movida pela OrigemFlutuante.
    }
}
