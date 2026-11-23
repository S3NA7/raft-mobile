using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Partículas reaproveitadas de coleta (P7-03): folhas ao coletar folha/planta e respingo
    /// ao coletar da água (via <see cref="Respingos.Em"/>).
    ///
    /// Usa um único sistema de partículas instanciado do prefab <c>FolhasColeta</c> (montado no editor)
    /// e emite sob demanda com <c>Emit</c>: zero criação/destruição por coleta e zero lixo por quadro.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class EfeitosColeta : MonoBehaviour
    {
        private static EfeitosColeta instancia;

        private ParticleSystem particulas;
        private ParticleSystem.Particle[] bufferParticulas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos() => instancia = null;

        private void Awake()
        {
            if (instancia != null && instancia != this)
            {
                Destroy(gameObject);
                return;
            }
            instancia = this;
            particulas = GetComponent<ParticleSystem>();
        }

        private void OnEnable() => OrigemFlutuante.Recentrou += AoRecentrar;

        private void OnDisable() => OrigemFlutuante.Recentrou -= AoRecentrar;

        private void OnDestroy()
        {
            if (instancia == this) instancia = null;
        }

        private void AoRecentrar(Vector3 deslocamento)
        {
            if (particulas == null || particulas.particleCount <= 0) return;
            if (particulas.main.simulationSpace != ParticleSystemSimulationSpace.World) return;

            int maximo = Mathf.Max(particulas.main.maxParticles, 16);
            if (bufferParticulas == null || bufferParticulas.Length < maximo)
            {
                bufferParticulas = new ParticleSystem.Particle[maximo];
            }

            int quantidade = particulas.GetParticles(bufferParticulas);
            for (int i = 0; i < quantidade; i++)
            {
                bufferParticulas[i].position += deslocamento;
            }
            particulas.SetParticles(bufferParticulas, quantidade);
        }

        /// <summary>
        /// Dispara o retorno visual adequado ao coletar um item: respingo se estava na água
        /// e folhas se for folha ou planta.
        /// </summary>
        public static void AoColetar(string idItem, Vector3 posicao, bool naAgua)
        {
            if (naAgua)
            {
                Vector3 superficie = posicao;
                if (Ondas.Instancia != null) superficie.y = Ondas.Instancia.AlturaEm(superficie);
                Respingos.Em(superficie, 0.42f);
            }

            if (EhFolhaOuPlanta(idItem))
            {
                Folhas(posicao + Vector3.up * 0.12f, idItem == "folha" ? 8 : 6);
            }
        }

        /// <summary>Emite um pequeno punhado de folhas no ponto indicado (ex.: coleta de folha ou horta).</summary>
        public static void Folhas(Vector3 posicao, int quantidade = 7)
        {
            if (quantidade <= 0) return;
            EfeitosColeta sistema = GarantirInstancia();
            if (sistema == null || sistema.particulas == null) return;

            var parametros = new ParticleSystem.EmitParams
            {
                position = posicao,
                applyShapeToPosition = true,
            };
            sistema.particulas.Emit(parametros, Mathf.Clamp(quantidade, 1, 16));
        }

        private static bool EhFolhaOuPlanta(string idItem)
        {
            return idItem == "folha" || idItem == "batata";
        }

        /// <summary>Revisão do Codex: prepara as partículas ao abrir a cena, não na primeira coleta.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void PrepararAoAbrir() => GarantirInstancia();

        private static EfeitosColeta GarantirInstancia()
        {
            if (instancia != null) return instancia;

            CatalogoEfeitos catalogo = CatalogoEfeitos.Atual;
            if (catalogo == null || catalogo.folhasColeta == null) return null;

            GameObject objeto = Instantiate(catalogo.folhasColeta);
            objeto.name = "Particulas folhas coleta";
            EfeitosColeta componente = objeto.GetComponent<EfeitosColeta>();
            if (componente == null) componente = objeto.AddComponent<EfeitosColeta>();
            instancia = componente;
            return instancia;
        }
    }
}
