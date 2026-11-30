using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Audio
{
    /// <summary>
    /// Toca os eventos de áudio (Resources/Audio/&lt;id&gt;). M2-04: pool FIXO de <see cref="Canais"/> AudioSources
    /// (sem criar nada por som, sem lixo por quadro), variação leve de tom, 3D com queda linear até a distância do
    /// evento (0 = som 2D de interface), pausa junto com o jogo (PausaJogo).
    /// </summary>
    public static class SistemaAudio
    {
        public const int Canais = 8;

        private static Dictionary<string, EventoAudio> eventos;
        private static AudioSource[] fontes;
        private static int[] prioridades;
        private static float[] inicio;

        public static void Tocar(string id, Vector3 posicao)
        {
            if (eventos == null) Carregar();
            if (id != null && eventos.TryGetValue(id, out EventoAudio evento)) Tocar(evento, posicao);
        }

        public static void Tocar(EventoAudio evento, Vector3 posicao)
        {
            if (evento == null || !evento.TemSom) return;
            AudioClip clipe = evento.clipes[evento.clipes.Length == 1 ? 0 : Random.Range(0, evento.clipes.Length)];
            if (clipe == null) return;
            if (fontes == null || fontes[0] == null) CriarFontes();

            int canal = EscolherCanal(evento.prioridade);
            if (canal < 0) return; // todos ocupados com sons mais importantes
            AudioSource fonte = fontes[canal];
            fonte.Stop();
            fonte.clip = clipe;
            fonte.volume = evento.volume * Configuracoes.VolumeEfeitos;
            fonte.pitch = 1f + Random.Range(-evento.variacaoTom, evento.variacaoTom);
            bool espacial = evento.distancia > 0f;
            fonte.spatialBlend = espacial ? 1f : 0f;
            fonte.maxDistance = espacial ? evento.distancia : 500f;
            fonte.transform.position = posicao;
            fonte.Play();
            prioridades[canal] = evento.prioridade;
            inicio[canal] = Time.unscaledTime;
        }

        /// <summary>Canal livre; senão o de menor prioridade (empate: o mais antigo) se não for mais importante.</summary>
        private static int EscolherCanal(int prioridade)
        {
            int pior = -1;
            for (int i = 0; i < fontes.Length; i++)
            {
                if (!fontes[i].isPlaying) return i;
                if (pior < 0 || prioridades[i] < prioridades[pior] ||
                    (prioridades[i] == prioridades[pior] && inicio[i] < inicio[pior])) pior = i;
            }
            return pior >= 0 && prioridades[pior] <= prioridade ? pior : -1;
        }

        private static void CriarFontes()
        {
            var raiz = new GameObject("Sistema de áudio");
            Object.DontDestroyOnLoad(raiz);
            fontes = new AudioSource[Canais];
            prioridades = new int[Canais];
            inicio = new float[Canais];
            for (int i = 0; i < Canais; i++)
            {
                var canal = new GameObject("Canal " + i);
                canal.transform.SetParent(raiz.transform, false);
                AudioSource fonte = canal.AddComponent<AudioSource>();
                fonte.playOnAwake = false;
                fonte.rolloffMode = AudioRolloffMode.Linear;
                fonte.minDistance = 2f;
                fonte.dopplerLevel = 0f;
                fontes[i] = fonte;
            }
        }

        private static void AoPausar(bool pausado) => AudioListener.pause = pausado;

        private const string ChaveMudo = "som_mudo";

        /// <summary>Som desligado no menu de pausa; fica salvo no aparelho.</summary>
        public static bool Mudo
        {
            get => PlayerPrefs.GetInt(ChaveMudo, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(ChaveMudo, value ? 1 : 0);
                PlayerPrefs.Save();
                AudioListener.volume = VolumeGeral;
            }
        }

        /// <summary>
        /// Mudo no menu, ou rodando pelo terminal (provas, fotos e medições automáticas no PC: sem som nas caixas
        /// do Arthur). O som continua passando pelo pool normalmente, só com o volume geral em zero.
        /// </summary>
        private static float VolumeGeral => Mudo || Application.isBatchMode ? 0f : Configuracoes.VolumeGeral;

        private static void AplicarVolume() => AudioListener.volume = VolumeGeral;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Iniciar()
        {
            AplicarVolume();
            Configuracoes.Mudou -= AplicarVolume;
            Configuracoes.Mudou += AplicarVolume;
            PausaJogo.Mudou -= AoPausar;
            PausaJogo.Mudou += AoPausar;
        }

        private static void Carregar()
        {
            eventos = new Dictionary<string, EventoAudio>();
            foreach (EventoAudio evento in Resources.LoadAll<EventoAudio>("Audio"))
                eventos[evento.name] = evento;
        }

        /// <summary>Para testes: o evento existe e tem som.</summary>
        public static bool TemSom(string id)
        {
            if (eventos == null) Carregar();
            return eventos.TryGetValue(id, out EventoAudio e) && e.TemSom;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            eventos = null;
            fontes = null;
            PausaJogo.Mudou -= AoPausar;
        }
    }
}
