using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Audio
{
    /// <summary>
    /// Toca ganchos de áudio (E1a, GDD seção 21). Hoje não há sons: tudo vira "não faz nada" sem custo.
    /// Quando os sons chegarem (P8/E13), este é o único lugar a completar (fontes reaproveitadas, 3D).
    /// </summary>
    public static class SistemaAudio
    {
        private static Dictionary<string, EventoAudio> eventos;

        /// <summary>Toca o gancho pelo id (nome do asset em Resources/Audio). Sem asset ou sem clipe, nada.</summary>
        public static void Tocar(string id, Vector3 posicao)
        {
            if (eventos == null) Carregar();
            if (id != null && eventos.TryGetValue(id, out EventoAudio evento)) Tocar(evento, posicao);
        }

        public static void Tocar(EventoAudio evento, Vector3 posicao)
        {
            if (evento == null || !evento.TemSom) return;
            AudioClip clipe = evento.clipes[Random.Range(0, evento.clipes.Length)];
            if (clipe == null) return;
            // Provisório até o P8: sem fonte reaproveitada ainda (só é chamado quando houver sons).
            AudioSource.PlayClipAtPoint(clipe, posicao, evento.volume);
        }

        private static void Carregar()
        {
            eventos = new Dictionary<string, EventoAudio>();
            foreach (EventoAudio evento in Resources.LoadAll<EventoAudio>("Audio"))
                eventos[evento.name] = evento;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => eventos = null;
    }
}
