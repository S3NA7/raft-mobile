using UnityEngine;

namespace Jogo.Jogador
{
    /// <summary>
    /// Moldura da pose: resolve ossos/animação em metros no FOV próprio e só então compensa a projeção.
    /// O cache só refaz a conta quando FOV/proporção mudam. Nenhuma alocação durante os quadros.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)]
    public sealed class EnquadramentoMao : MonoBehaviour
    {
        private Camera cameraJogador;
        private Transform moldura;
        private Vector3 escala = Vector3.one;
        private float ultimoFov = -1f, ultimaProporcao = -1f;
        private bool ultimoCanhoto;

        public void Preparar()
        {
            if (moldura != null) return;
            cameraJogador = GetComponentInParent<Camera>();
            if (cameraJogador == null) return;
            moldura = new GameObject("Enquadramento da mao").transform;
            moldura.SetParent(transform.parent, false);
            transform.SetParent(moldura, false);
        }

        public void IniciarPose()
        {
            if (moldura != null) moldura.localScale = Vector3.one;
        }

        public Vector3 Suspender()
        {
            Vector3 anterior = moldura != null ? moldura.localScale : Vector3.one;
            IniciarPose();
            return anterior;
        }

        public void Repor(Vector3 anterior)
        {
            if (moldura != null) moldura.localScale = anterior;
        }

        // Também acompanha o FOV do fotógrafo quando AnimacaoMao está desativada.
        private void LateUpdate() => Aplicar();

        public void Aplicar()
        {
            if (moldura == null || cameraJogador == null) return;
            float fov = cameraJogador.fieldOfView, proporcao = cameraJogador.aspect;
            bool canhoto = Jogo.Core.Configuracoes.Canhoto;
            if (fov != ultimoFov || proporcao != ultimaProporcao || canhoto != ultimoCanhoto)
            {
                ultimoCanhoto = canhoto;
                ultimoFov = fov;
                ultimaProporcao = proporcao;
                escala = ProjecaoMao.Escala(fov, proporcao);
                // V1-05: o modo canhoto espelha a mão e o item, e as zonas livres da tela são espelhadas junto.
                if (canhoto) escala.x = -escala.x;
            }
            moldura.localScale = escala;
        }
    }
}
