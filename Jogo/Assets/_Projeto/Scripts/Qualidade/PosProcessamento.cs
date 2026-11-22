using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Pós-processamento leve (P1-05): o perfil (tonemapping neutro, ajuste de cor, bloom e vinheta)
    /// fica no Volume global da cena, montado pelo MontarCena. Este componente só liga o bloom no
    /// perfil de qualidade mais alto (é a parte mais cara); no Baixo o GerenciadorQualidade desliga
    /// o pós-processamento inteiro na câmera.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class PosProcessamento : MonoBehaviour
    {
        private Bloom bloom;
        private int nivelAplicado = -1;

        private void Start()
        {
            // "profile" (e não "sharedProfile") cria uma cópia só desta partida: o asset não muda.
            Volume volume = GetComponent<Volume>();
            if (volume.profile != null) volume.profile.TryGet(out bloom);
        }

        private void Update()
        {
            int nivel = QualitySettings.GetQualityLevel();
            if (nivel == nivelAplicado) return;
            nivelAplicado = nivel;
            if (bloom != null) bloom.active = nivel >= QualitySettings.count - 1;
        }
    }
}
