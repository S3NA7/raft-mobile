using Jogo.Core;
using Jogo.Puzzles;
using UnityEngine;

namespace Jogo.Mundo.Pirata
{
    /// <summary>
    /// Recompensa do puzzle "O mapa rasgado" (E10): quando os 3 pedaços de mapa são encaixados
    /// na MesaMapa, acende as 3 marcas luminosas sobre as alavancas nas ruínas do forte e exibe
    /// um aviso curto indicando onde elas ficam.
    /// </summary>
    public class RecompensaRevelarMapa : RecompensaPuzzle
    {
        [Tooltip("Objetos de marcação (faróis emissivos) ativados sobre as 3 alavancas nas ruínas.")]
        [SerializeField] private GameObject[] marcasAlavancas = new GameObject[0];

        [Tooltip("Chave de texto do aviso exibido ao completar o mapa.")]
        [SerializeField] private string chaveAviso = "pirata.mapa_revelado";

        public override void Executar(string idPuzzle, Vector3 origem)
        {
            LigarMarcas();
            if (!string.IsNullOrEmpty(chaveAviso))
                Partida.Instancia?.Avisar(Textos.T(chaveAviso));
        }

        public override void AplicarEstadoResolvido()
        {
            LigarMarcas();
        }

        private void LigarMarcas()
        {
            if (marcasAlavancas == null) return;
            for (int i = 0; i < marcasAlavancas.Length; i++)
            {
                if (marcasAlavancas[i] != null)
                    marcasAlavancas[i].SetActive(true);
            }
        }
    }
}
