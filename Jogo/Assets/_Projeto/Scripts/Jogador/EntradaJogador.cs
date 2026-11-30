using Jogo.Core;
using Jogo.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Jogo.Jogador
{
    /// <summary>
    /// Lê os controles de toque da HUD e preenche <see cref="Entrada"/>.
    /// Só no editor do Unity, para testar: WASD anda, botão direito + mouse olha,
    /// Espaço pula, F (segurar) gancho, E usar, Q lança.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class EntradaJogador : MonoBehaviour
    {
        [Tooltip("Graus por pixel ao arrastar o dedo.")]
        [SerializeField] private float sensibilidadeToque = 0.15f;
        [Tooltip("Graus por pixel ao mover o mouse.")]
        // O mouse só é lido no editor (#if UNITY_EDITOR). No APK o campo sobra, mas não pode sumir:
        // campo salvo na cena precisa existir nos dois, senão o Unity reclama de layout diferente.
#pragma warning disable CS0414
        [SerializeField] private float sensibilidadeMouse = 0.12f;
#pragma warning restore CS0414

        private FerramentasJogador ferramentas;
        private bool principalAntes, esperarSoltar;

        /// <summary>Arco ou besta puxados, ou operando o canhão: vale a sensibilidade de mirar (V1-05).</summary>
        private bool Mirando()
        {
            if (ferramentas == null)
            {
                Partida partida = Partida.Instancia;
                if (partida == null || partida.Jogador == null || !partida.Jogador.Transform.TryGetComponent(out ferramentas)) return false;
            }
            Jogo.Combate.Arma arma = ferramentas.Combate;
            return arma != null && (arma.Canhao != null || arma.Carga > 0f);
        }

        private void Update()
        {
            Vector2 mover = Vector2.zero;
            Vector2 olhar = Vector2.zero;
            bool pular = false, pularSegurando = false, gancho = false, interagir = false, atacar = false;

            // Toque
            if (ControlesToque.Joystick != null) mover = ControlesToque.Joystick.Valor;
            if (ControlesToque.Olhar != null) olhar = ControlesToque.Olhar.ConsumirMovimento() * sensibilidadeToque;
            if (ControlesToque.Pular != null) { pular = ControlesToque.Pular.ConsumirToque(); pularSegurando = ControlesToque.Pular.Segurando; }
            if (ControlesToque.Gancho != null) gancho = ControlesToque.Gancho.Segurando;
            if (ControlesToque.Interagir != null) interagir = ControlesToque.Interagir.ConsumirToque();
            if (ControlesToque.Atacar != null) atacar = ControlesToque.Atacar.ConsumirToque();

#if UNITY_EDITOR
            // Teclado e mouse: só para testar no editor (o jogo é para Android).
            Keyboard teclado = Keyboard.current;
            if (teclado != null)
            {
                var teclas = new Vector2(
                    (teclado.dKey.isPressed ? 1f : 0f) - (teclado.aKey.isPressed ? 1f : 0f),
                    (teclado.wKey.isPressed ? 1f : 0f) - (teclado.sKey.isPressed ? 1f : 0f));
                if (teclas != Vector2.zero) mover = teclas.normalized;
                pular |= teclado.spaceKey.wasPressedThisFrame;
                pularSegurando |= teclado.spaceKey.isPressed;
                gancho |= teclado.fKey.isPressed;
                interagir |= teclado.eKey.wasPressedThisFrame;
                atacar |= teclado.qKey.wasPressedThisFrame;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed) olhar += mouse.delta.ReadValue() * sensibilidadeMouse;
#endif

            if (olhar != Vector2.zero)
            {
                olhar *= Mirando() ? Configuracoes.SensibilidadeMira : Configuracoes.SensibilidadeOlhar;
                if (Configuracoes.InverterY) olhar.y = -olhar.y;
            }

            if (Entrada.AcaoBloqueada)
            {
                mover = Vector2.zero;
                olhar = Vector2.zero;
                pular = pularSegurando = interagir = atacar = false;
            }

            // Construindo, o botão principal confirma a peça. Se a construção fechar com ele apertado, a ferramenta só
            // volta a valer depois que o jogador soltar o botão (senão lançaria o gancho sem querer).
            bool confirmar = false;
            if (Entrada.ModoConstrucao)
            {
                confirmar = gancho && !principalAntes && !Entrada.AcaoBloqueada;
                esperarSoltar = gancho;
                principalAntes = gancho;
                gancho = false;
            }
            else
            {
                principalAntes = gancho;
                if (!gancho) esperarSoltar = false;
                else if (esperarSoltar) gancho = false;
            }
            Entrada.ConfirmarConstrucao = confirmar;

            Entrada.Mover = mover;
            Entrada.Olhar = olhar;
            Entrada.Pular = pular;
            Entrada.PularSegurando = pular || pularSegurando;
            Entrada.AtualizarAcaoPrincipal(gancho);
            Entrada.Interagir = interagir;
            Entrada.Atacar = atacar;
        }
    }
}
