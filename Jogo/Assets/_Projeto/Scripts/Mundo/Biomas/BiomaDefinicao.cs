using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Uma ilha temática (E4, GDD seção 7): dados que o SistemaIlhas usa para liberar, posicionar e carregar
    /// a cena aditiva dela. Os assets ficam em Resources/Biomas/. A cena precisa estar no build.
    /// </summary>
    [CreateAssetMenu(fileName = "Bioma", menuName = "Jogo/Bioma (ilha temática)")]
    public class BiomaDefinicao : ScriptableObject
    {
        [Header("Identificação")]
        public string id = "comum";
        [Tooltip("Chave do nome na tabela de textos (ex.: bioma.savana).")]
        public string chaveNome = "bioma.comum";
        [Min(1)] public int nivelMinimo = 1;
        [Tooltip("Itens/equipamentos para ENTRAR de verdade (ex.: tocha). O nível só revela a ilha.")]
        public string[] preRequisitos = new string[0];

        [Header("Cena")]
        [Tooltip("Nome da cena aditiva (sem câmera, luz, Volume ou RenderSettings próprios: GDD 0.2).")]
        public string nomeCena = "";
        [Tooltip("Raio da praia na linha d'água (m), para a água rasa e a espuma do mar.")]
        [Min(1f)] public float raioPraia = 12f;

        [Header("Ambiente (mistura suave perto da ilha)")]
        public bool sobrescreverAmbiente;
        public Color corNeblina = new Color(0.75f, 0.82f, 0.9f);
        [Range(0f, 1f)] public float forcaAmbiente = 0.5f;

        [Header("Conteúdo")]
        [Range(0, 3)] public int calorBase;
        public string[] recursos = new string[0];
        public string[] puzzles = new string[0];
        public string[] colecionaveis = new string[0];
        [Tooltip("Id do EventoAudio da música (Resources/Audio). Vazio = sem música.")]
        public string musica = "";
    }
}
