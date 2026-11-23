using Jogo.Core;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Progressao
{
    /// <summary>
    /// Liga a progressão (E2) aos outros sistemas sem que eles se conheçam (GDD seção 17, item 3):
    /// o nível revela as ilhas temáticas (E4), descobrir uma ilha dá XP uma vez só e a ilha temática
    /// revelada aparece na bússola. Criado sozinho ao abrir uma cena com Partida.
    /// </summary>
    public class LigacoesProgressao : MonoBehaviour
    {
        private AlvoIlhaTematica alvoIlha;
        private EventosPartida eventos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegistrarCriacao()
        {
            // "Novo jogo" recarrega a cena: nasce de novo junto com a Partida (revisão do Antigravity).
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= AoCarregarCena;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += AoCarregarCena;
            Criar();
        }

        private static void AoCarregarCena(UnityEngine.SceneManagement.Scene cena, UnityEngine.SceneManagement.LoadSceneMode modo)
        {
            if (modo == UnityEngine.SceneManagement.LoadSceneMode.Single) Criar();
        }

        private static void Criar()
        {
            if (Partida.Instancia == null || FindAnyObjectByType<LigacoesProgressao>() != null) return;
            new GameObject("Ligações da progressão").AddComponent<LigacoesProgressao>();
        }

        private void OnEnable()
        {
            SistemaIlhas.LerNivel = LerNivel;
            SistemaIlhas.IlhaDescoberta += AoDescobrirIlha;
            Ilha.PrimeiraChegada += AoChegarIlhaComum;
            alvoIlha = new AlvoIlhaTematica();
            RegistroBussola.Registrar(alvoIlha);

            // Fontes de XP que vieram com a E1b (construir e tubarão), pelos eventos da partida.
            eventos = Partida.Instancia != null ? Partida.Instancia.Eventos : null;
            if (eventos != null)
            {
                eventos.Construiu += AoConstruir;
                eventos.TubaraoEspantado += AoEspantarTubarao;
                eventos.TubaraoMorto += AoMatarTubarao;
            }
        }

        private void OnDisable()
        {
            SistemaIlhas.IlhaDescoberta -= AoDescobrirIlha;
            Ilha.PrimeiraChegada -= AoChegarIlhaComum;
            if (SistemaIlhas.LerNivel == (System.Func<int>)LerNivel) SistemaIlhas.LerNivel = () => 1;
            RegistroBussola.Remover(alvoIlha);
            if (eventos != null)
            {
                eventos.Construiu -= AoConstruir;
                eventos.TubaraoEspantado -= AoEspantarTubarao;
                eventos.TubaraoMorto -= AoMatarTubarao;
                eventos = null;
            }
        }

        private static void Ganhar(string fonte, string idUnico = null)
        {
            if (SistemaProgressao.Instancia != null) SistemaProgressao.Instancia.GanharXPPadrao(fonte, idUnico);
        }

        private static void AoConstruir(string tipo) => Ganhar(FontesXP.Construir);
        private static void AoChegarIlhaComum() => Ganhar(FontesXP.Ilha, "ilha/comum");
        private static void AoEspantarTubarao() => Ganhar(FontesXP.TubaraoEspantar);
        private static void AoMatarTubarao() => Ganhar(FontesXP.TubaraoMatar);

        private static int LerNivel() => SistemaProgressao.Instancia != null ? SistemaProgressao.Instancia.Nivel : 1;

        private static void AoDescobrirIlha(string idBioma)
        {
            if (SistemaProgressao.Instancia != null)
                SistemaProgressao.Instancia.GanharXPPadrao(FontesXP.Ilha, "ilha/" + idBioma);
        }

        /// <summary>A ilha temática revelada e ainda não visitada, vista pela bússola.</summary>
        private sealed class AlvoIlhaTematica : IAlvoBussola
        {
            public TipoAlvoBussola Tipo => TipoAlvoBussola.Ilha;
            public int Prioridade => 10;

            public bool Ativo => SistemaIlhas.Instancia != null && SistemaIlhas.Instancia.TemAlvo(out _, out _);

            public Vector3 PosicaoMundo
            {
                get
                {
                    if (SistemaIlhas.Instancia != null && SistemaIlhas.Instancia.TemAlvo(out Vector3 posicao, out _))
                        return posicao;
                    return Vector3.zero;
                }
            }
        }
    }
}
