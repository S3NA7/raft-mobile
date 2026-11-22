using UnityEngine;

namespace Jogo.Audio
{
    /// <summary>
    /// Gancho de áudio (E1a, GDD seção 21): um som com id, clipes e regras. Enquanto não houver clipe,
    /// tocar não faz nada. Os assets ficam em Resources/Audio/ (o nome do asset é o id, ex.: "tubarao_mordida").
    /// </summary>
    [CreateAssetMenu(fileName = "EventoAudio", menuName = "Jogo/Evento de áudio")]
    public class EventoAudio : ScriptableObject
    {
        public AudioClip[] clipes = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Distância máxima em que se ouve (m). 0 = som 2D (interface).")]
        [Min(0f)] public float distancia = 30f;
        [Tooltip("Maior = toca mesmo quando já há muitos sons.")]
        public int prioridade = 128;
        [Range(0f, 0.5f)] public float variacaoTom = 0.05f;

        public bool TemSom => clipes != null && clipes.Length > 0;
    }
}
