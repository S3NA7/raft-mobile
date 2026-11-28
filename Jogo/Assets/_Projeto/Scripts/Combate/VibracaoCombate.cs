using System;
using Jogo.UI;
using UnityEngine;

namespace Jogo.Combate
{
    /// <summary>Pulsos de combate com o mesmo ajuste global dos controles, sem boxing por acerto.</summary>
    public sealed class VibracaoCombate : IDisposable
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject vibrador;
        private IntPtr metodoVibrar;
        private readonly jvalue[] argumentos = new jvalue[1];
        private float ultimaVibracao = float.NegativeInfinity;
        private int ultimaDuracao;
        private bool disponivel;
#endif

        /// <summary>Resolve o serviço e o método durante o aquecimento, nunca no meio do combate.</summary>
        public void Inicializar()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (vibrador != null) return;
            try
            {
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var atividade = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrador = atividade.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrador == null) return;
                metodoVibrar = AndroidJNIHelper.GetMethodID(vibrador.GetRawClass(), "vibrate", "(J)V");
                disponivel = metodoVibrar != IntPtr.Zero;
            }
            catch (Exception)
            {
                Dispose();
            }
#endif
        }

        public void Vibrar(bool forte)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!disponivel || !ControlesToque.VibracaoAtiva) return;
            var config = ConfiguracaoCombate.Atual;
            if (config == null) return;
            int duracao = Mathf.Max(1, forte ? config.vibracaoForteMs : config.vibracaoAcertoMs);
            float agora = Time.unscaledTime;
            // Um ponto fraco pode reforçar um pulso comum ainda em curso; não o contrário.
            if (agora - ultimaVibracao < config.intervaloVibracao && duracao <= ultimaDuracao) return;
            argumentos[0].j = duracao;
            AndroidJNI.CallVoidMethod(vibrador.GetRawObject(), metodoVibrar, argumentos);
            IntPtr erro = AndroidJNI.ExceptionOccurred();
            if (erro != IntPtr.Zero)
            {
                AndroidJNI.ExceptionClear();
                AndroidJNI.DeleteLocalRef(erro);
                disponivel = false;
                return;
            }
            ultimaVibracao = agora;
            ultimaDuracao = duracao;
#endif
        }

        public void Dispose()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            disponivel = false;
            vibrador?.Dispose();
            vibrador = null;
            metodoVibrar = IntPtr.Zero;
#endif
        }
    }
}
