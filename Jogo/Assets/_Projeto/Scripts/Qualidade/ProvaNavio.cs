using System.Collections;
using System.IO;
using System.Text;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Interacao;
using Jogo.Inimigos.Piratas;
using Jogo.Jogador;
using Jogo.Mundo;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Prova do "pronto quando" da E9 (GDD seção 25): o jogador vence, aborda, anda no convés com ondas grandes
    /// SEM escorregar nem atravessar e saqueia; o navio afunda e a memória volta ao normal. Roda no Play pelo
    /// editor (ferramentas\provar-navio.ps1). Relatório em Logs\prova-navio.txt.
    /// </summary>
    [DefaultExecutionOrder(10)] // depois da EntradaJogador (-150), antes do JogadorControle (50)
    public class ProvaNavio : TarefaDePlay
    {
        private Vector2 mover;

        // M1-02/M2-02: provar-navio.ps1 -Fotos guarda quadros dos estados (chegada, aviso do canhão, atirador,
        // rendição e convés) em Capturas\navio-T<tier>\, com uma câmera à parte (a do jogador não se mexe).
        private bool fotos;
        private string pastaFotos;
        private Camera cameraFoto;
        private RenderTexture texturaFoto;

        private void Update()
        {
            if (mover != Vector2.zero) Entrada.Mover = mover;
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(2f);
            var rel = new StringBuilder();
            rel.AppendLine("Prova do navio E9 — " + System.DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            Partida partida = Partida.Instancia;
            DiretorEncontros diretor = DiretorEncontros.Instancia;
            float espera = 10f;
            while (diretor == null && espera > 0f) { espera -= Time.deltaTime; yield return null; diretor = DiretorEncontros.Instancia; }
            if (partida == null || partida.Jogador == null || diretor == null) { Terminar(false, "faltou Partida, Jogador ou DiretorEncontros"); yield break; }
            JogadorControle jogador = (JogadorControle)partida.Jogador;
            partida.Invencivel = true;

            var progressao = Jogo.Progressao.SistemaProgressao.Instancia;
            for (int i = 0; i < 40 && progressao != null && progressao.Nivel < 6; i++)
                progressao.GanharXP("prova", Mathf.Max(1, progressao.XPProximoNivel - progressao.XP));

            // Ondas grandes: a tempestade forte da cena de estresse (pior caso para andar no convés).
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null) { tempestade.Relampagos = false; tempestade.Definir(1f, imediato: true); }

            System.GC.Collect();
            yield return null;
            long memoriaAntes = Profiler.GetTotalAllocatedMemoryLong();

            // Tier pedido por provar-navio.ps1 -Tier N (padrão 1).
            int tier = int.TryParse(System.Environment.GetEnvironmentVariable("JOGO_TIER_NAVIO"), out int tierLido) ? Mathf.Clamp(tierLido, 1, 3) : 1;
            fotos = System.Environment.GetEnvironmentVariable("JOGO_FOTOS_NAVIO") == "1";
            if (fotos)
            {
                pastaFotos = Path.Combine(PastaCapturas, "navio-T" + tier);
                Directory.CreateDirectory(pastaFotos);
                foreach (string velho in Directory.GetFiles(pastaFotos, "*.png")) File.Delete(velho);
                // Fotos de dia e com tempo bom; a tempestade (pior caso para andar) volta antes do teste do convés.
                partida.Estado.horaDoDia = 0.42f;
                if (tempestade != null) tempestade.Definir(0f, imediato: true);
                // Os andares provisórios da cena de estresse tampam a vista do convés (como no FotografoVistas).
                foreach (Transform filho in partida.Jangada.transform)
                    if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(false);
            }
            if (tier >= 2)
                for (int i = 0; i < 40 && progressao != null && progressao.Nivel < 11; i++)
                    progressao.GanharXP("prova", Mathf.Max(1, progressao.XPProximoNivel - progressao.XP));
            diretor.ForcarNavioAgora(tier);
            espera = 10f;
            while (diretor.NavioAtivo == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
            NavioPirata navio = diretor.NavioAtivo;
            if (navio == null) { Terminar(false, "o navio não surgiu (ForcarNavioAgora)"); yield break; }
            rel.AppendLine($"tier {navio.Tier} (pedido {tier}) surgiu a {Vector3.Distance(navio.transform.position, partida.Jangada.transform.position):0} m da jangada, estado {navio.EstadoAtual}");
            bool tierOk = navio.Tier == tier;
            if (fotos)
            {
                StartCoroutine(VigiarAnelDoCanhao(navio));
                float chegando = Time.time;
                while (navio != null && Vector3.Distance(navio.transform.position, partida.Jangada.transform.position) > 55f && Time.time - chegando < 25f) yield return null;
                if (navio != null) FotografarNavio("1-chegada", partida, navio, 3f, 50f);
            }

            if (tier >= 2)
            {
                // A tripulação atira de verdade enquanto o navio se aproxima e circula (com aviso).
                int antes = AtiradorPirata.TirosDisparados;
                float combate = Time.time;
                bool fotoAtirador = false;
                while (AtiradorPirata.TirosDisparados - antes < 2 && Time.time - combate < 60f)
                {
                    // O brilho do cano aparece 0,6–0,8 s antes do tiro: a foto sai logo antes do 1º disparo.
                    if (fotos && !fotoAtirador && AtiradorPirata.TirosDisparados - antes >= 1)
                    {
                        fotoAtirador = true;
                        FotografarNavio("3-atirador", partida, navio, 3f, 22f);
                    }
                    yield return null;
                }
                int tirosTripulacao = AtiradorPirata.TirosDisparados - antes;
                rel.AppendLine($"atiradores dispararam {tirosTripulacao} vez(es) em {Time.time - combate:0} s (estado {navio.EstadoAtual}) → {(tirosTripulacao >= 2 ? "OK" : "FALHOU")}");
                tierOk &= tirosTripulacao >= 2;
            }
            else yield return new WaitForSeconds(3f);
            if (fotos)
            {
                // Dá tempo ao canhão de mirar (o anel de aviso é fotografado pela VigiarAnelDoCanhao).
                float mira = Time.time;
                while (!fotoAnel && Time.time - mira < 30f) yield return null;
            }
            diretor.RenderNavioAtivo();
            float inicio = Time.time;
            while (navio != null && navio.EstadoAtual != EstadoNavio.Abordavel && Time.time - inicio < 150f) yield return null;
            bool abordavel = navio != null && navio.EstadoAtual == EstadoNavio.Abordavel;
            rel.AppendLine($"rendido → abordável: {(abordavel ? "SIM" : "NÃO")} em {Time.time - inicio:0} s (estado {(navio != null ? navio.EstadoAtual.ToString() : "sumiu")})");
            if (!abordavel) { Fim(rel, false); yield break; }
            if (fotos)
            {
                yield return new WaitForSeconds(2.5f); // bandeira branca subindo e destaque da prancha
                FotografarNavio("4-rendido", partida, navio, 3f, 40f);
            }

            // Abordar pela prancha (Usar "Atravessar").
            var contexto = new ContextoInteracao(partida, null);
            PontoPrancha ponto = FindAnyObjectByType<PontoPrancha>();
            bool abordou = ponto != null && ponto.PodeInteragir(contexto) && ponto.Interagir(contexto) == ResultadoInteracao.Concluida;
            yield return null;
            abordou &= jogador.NaPlataforma && ReferenceEquals(jogador.Plataforma, navio.Plataforma);
            rel.AppendLine($"abordou pela prancha: {(abordou ? "SIM" : "NÃO")}");
            if (!abordou)
            {
                int pontos = FindObjectsByType<PontoPrancha>(FindObjectsSortMode.None).Length;
                rel.AppendLine($"   diagnóstico: pontos de prancha {pontos}; ponto {(ponto != null ? ponto.transform.position.ToString("F1") : "nenhum")}; " +
                    $"pode interagir {(ponto != null && ponto.PodeInteragir(contexto))}; na plataforma {jogador.NaPlataforma}; " +
                    $"plataforma é o navio {ReferenceEquals(jogador.Plataforma, navio.Plataforma)}; jogador {jogador.transform.position.ToString("F1")}; navio {navio.transform.position.ToString("F1")}");
            }
            if (!abordou) { Fim(rel, false); yield break; }
            if (fotos && Camera.main != null)
            {
                yield return null;
                Transform olho = Camera.main.transform;
                Fotografar("5-conves", olho.position, olho.position + olho.forward, Camera.main.fieldOfView);
            }
            // As fotos foram com tempo bom; o teste do convés volta ao pior caso (ondas grandes) DEPOIS de embarcar
            // (ligar antes desalinhava a prancha e o embarque falhava só no modo -Fotos).
            if (fotos && tempestade != null) tempestade.Definir(1f, imediato: true);

            // Parado 6 s com ondas grandes: a posição local não pode mudar (não escorrega).
            Vector3 parado = jogador.PosicaoLocalNaPlataforma;
            float abaixoDoPiso = 0f;
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                abaixoDoPiso = Mathf.Max(abaixoDoPiso, AbaixoDoPiso(jogador, navio));
                yield return null;
            }
            float escorregou = new Vector2(jogador.PosicaoLocalNaPlataforma.x - parado.x, jogador.PosicaoLocalNaPlataforma.z - parado.z).magnitude;
            bool semEscorregar = escorregou < 0.02f && jogador.NaPlataforma;
            rel.AppendLine($"parado 6 s no convés: escorregou {escorregou * 100f:0.0} cm → {(semEscorregar ? "OK" : "FALHOU")}");

            // Andando 12 s em várias direções (frente, trás, lados): nunca abaixo do piso, nunca cai na água.
            // 8 direções (as diagonais levam aos cantos e à proa, onde as amuradas deixavam frestas).
            Vector2[] direcoes = { Vector2.up, Vector2.down, Vector2.right, Vector2.left,
                new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, -0.7f) };
            bool caiu = false;
            for (int d = 0; d < direcoes.Length; d++)
            {
                mover = direcoes[d];
                for (float t = 0f; t < 3f; t += Time.deltaTime)
                {
                    if (!jogador.NaPlataforma) caiu = true;
                    else abaixoDoPiso = Mathf.Max(abaixoDoPiso, AbaixoDoPiso(jogador, navio));
                    yield return null;
                }
            }
            mover = Vector2.zero;
            bool semAtravessar = abaixoDoPiso < 0.01f && !caiu;
            rel.AppendLine($"andando 24 s em 8 direções (amuradas e bordas seguram): {(caiu ? "CAIU" : "ficou no convés")}, pior afundada no piso {abaixoDoPiso * 100f:0.0} cm → {(semAtravessar ? "OK" : "FALHOU")}");

            // Saquear tudo.
            int saqueados = 0, total = 0;
            ContainerSaqueNavio[] containers = navio.GetComponentsInChildren<ContainerSaqueNavio>(true);
            foreach (ContainerSaqueNavio c in containers)
            {
                total++;
                if (c.PodeInteragir(contexto) && c.Interagir(contexto) == ResultadoInteracao.Concluida) saqueados++;
                yield return null;
            }
            bool saqueou = total > 0 && saqueados == total;
            rel.AppendLine($"saqueou {saqueados}/{total} → {(saqueou ? "OK" : "FALHOU")}");

            // Afunda e some; o jogador volta para a água/jangada sem ficar preso.
            IPlataforma conves = navio.Plataforma;
            inicio = Time.time;
            while (diretor.NavioAtivo != null && Time.time - inicio < 40f) yield return null;
            bool sumiu = diretor.NavioAtivo == null;
            yield return new WaitForSeconds(1f);
            bool jogadorLivre = !jogador.NaPlataforma || !ReferenceEquals(jogador.Plataforma, conves);
            rel.AppendLine($"afundou e sumiu: {(sumiu ? "SIM" : "NÃO")} em {Time.time - inicio:0} s; jogador fora do navio: {(jogadorLivre ? "SIM" : "NÃO")}");

            // Memória: o 1º navio carrega o prefab e enche os pools (fica, de propósito). Volta ao normal =
            // um 2º navio inteiro (surgir, render, saquear, afundar) não deixa nada a mais.
            yield return Limpar();
            long memoriaUm = Profiler.GetTotalAllocatedMemoryLong();
            rel.AppendLine($"memória do 1º navio (prefab + pools, uma vez só): {(memoriaUm - memoriaAntes) / 1048576f:+0.0;-0.0} MB");
            // 2 navios extras: o 2º ainda pode carregar coisas pela 1ª vez (itens novos do saque); vazamento de
            // verdade cresce a CADA navio, então o critério é o 3º não somar (≤ 1 MB) — no editor a medida oscila.
            bool extrasOk = true;
            long memoriaAnterior = memoriaUm;
            float ultimoAumento = 0f;
            for (int extra = 2; extra <= 3; extra++)
            {
                diretor.ForcarNavioAgora(tier);
                espera = 10f;
                while (diretor.NavioAtivo == null && espera > 0f) { espera -= Time.deltaTime; yield return null; }
                NavioPirata outro = diretor.NavioAtivo;
                bool ok = outro != null;
                if (ok)
                {
                    yield return new WaitForSeconds(2f);
                    diretor.RenderNavioAtivo();
                    inicio = Time.time;
                    while (outro != null && !outro.PodeSaquear && Time.time - inicio < 60f) yield return null;
                    foreach (ContainerSaqueNavio c in outro.GetComponentsInChildren<ContainerSaqueNavio>(true))
                    {
                        if (c.PodeInteragir(contexto)) c.Interagir(contexto);
                        yield return null;
                    }
                    inicio = Time.time;
                    while (diretor.NavioAtivo != null && Time.time - inicio < 40f) yield return null;
                    ok = diretor.NavioAtivo == null;
                }
                yield return Limpar();
                long memoria = Profiler.GetTotalAllocatedMemoryLong();
                ultimoAumento = (memoria - memoriaAnterior) / (1024f * 1024f);
                rel.AppendLine($"{extra}º navio completo: {(ok ? "sumiu" : "NÃO sumiu")}; memória {memoriaAnterior / 1048576f:0.0} → {memoria / 1048576f:0.0} MB ({ultimoAumento:+0.0;-0.0} MB)");
                memoriaAnterior = memoria;
                extrasOk &= ok;
            }
            bool memoriaOk = extrasOk && ultimoAumento <= 1f;
            rel.AppendLine($"memória estável (o último navio não somou mais de 1 MB): {(memoriaOk ? "OK (volta ao normal)" : "FALHOU")}");

            Fim(rel, tierOk && semEscorregar && semAtravessar && saqueou && sumiu && jogadorLivre && memoriaOk);
        }

        private bool fotoAnel;

        private IEnumerator VigiarAnelDoCanhao(NavioPirata navio)
        {
            float inicio = Time.time;
            while (!fotoAnel && Time.time - inicio < 90f)
            {
                AnelImpactoNavio anel = FindAnyObjectByType<AnelImpactoNavio>();
                if (anel != null && anel.isActiveAndEnabled)
                {
                    yield return new WaitForSeconds(0.6f); // o preenchimento já começou a avançar
                    if (anel == null || !anel.isActiveAndEnabled || navio == null) continue;
                    FotografarAviso(anel.transform.position, navio);
                    fotoAnel = true;
                }
                yield return null;
            }
        }

        /// <summary>
        /// A8-09: o anel de aviso E o navio no mesmo quadro. A câmera fica atrás do anel (do lado oposto ao
        /// navio) e no alto, mira o meio do caminho entre os dois e abre o campo de visão até os dois caberem.
        /// </summary>
        private void FotografarAviso(Vector3 anel, NavioPirata navio)
        {
            Vector3 alvoNavio = navio.transform.position + Vector3.up * 5f;
            Vector3 paraNavio = alvoNavio - anel;
            paraNavio.y = 0f;
            paraNavio = paraNavio.sqrMagnitude > 0.01f ? paraNavio.normalized : Vector3.forward;
            Vector3 de = anel - paraNavio * 9f + Vector3.up * 5.5f;
            Vector3 dirAnel = (anel - de).normalized, dirNavio = (alvoNavio - de).normalized;
            float fov = Mathf.Clamp(Vector3.Angle(dirAnel, dirNavio) + 24f, 50f, 85f);
            Fotografar("2-aviso-canhao", de, de + (dirAnel + dirNavio).normalized * 10f, fov);
            if (cameraFoto == null) return;
            Debug.Log($"[ProvaNavio] foto 2-aviso-canhao: anel na tela {cameraFoto.WorldToViewportPoint(anel):0.00}, " +
                      $"navio na tela {cameraFoto.WorldToViewportPoint(alvoNavio):0.00} (dentro = 0 a 1), campo de visão {fov:0}°");
        }

        private void FotografarNavio(string nome, Partida partida, NavioPirata navio, float altura, float fov)
        {
            Vector3 de = partida.Jangada.CentroMundo + Vector3.up * altura;
            Fotografar(nome, de, navio.transform.position + Vector3.up * 4f, fov);
        }

        private void Fotografar(string nome, Vector3 de, Vector3 para, float fov)
        {
            try
            {
                if (cameraFoto == null)
                {
                    var objeto = new GameObject("Câmera das fotos da prova");
                    cameraFoto = objeto.AddComponent<Camera>();
                    if (Camera.main != null) cameraFoto.CopyFrom(Camera.main);
                    cameraFoto.enabled = false;
                    // Enquadramento da mão (A8-02) e conta da projeção na proporção da foto.
                    cameraFoto.aspect = 1560f / 720f;
                    if (Camera.main != null) Camera.main.aspect = 1560f / 720f;
                    texturaFoto = new RenderTexture(1560, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                }
                cameraFoto.fieldOfView = fov;
                cameraFoto.transform.SetPositionAndRotation(de, Quaternion.LookRotation(para - de));
                var pedido = new RenderPipeline.StandardRequest { destination = texturaFoto };
                if (RenderPipeline.SupportsRenderRequest(cameraFoto, pedido)) RenderPipeline.SubmitRenderRequest(cameraFoto, pedido);
                else
                {
                    cameraFoto.targetTexture = texturaFoto;
                    cameraFoto.Render();
                    cameraFoto.targetTexture = null;
                }
                RenderTexture antes = RenderTexture.active;
                RenderTexture.active = texturaFoto;
                var leitura = new Texture2D(texturaFoto.width, texturaFoto.height, TextureFormat.RGB24, false);
                leitura.ReadPixels(new Rect(0, 0, texturaFoto.width, texturaFoto.height), 0, 0);
                leitura.Apply();
                RenderTexture.active = antes;
                File.WriteAllBytes(Path.Combine(pastaFotos, nome + ".png"), leitura.EncodeToPNG());
                Destroy(leitura);
                Debug.Log($"[ProvaNavio] foto {nome}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[ProvaNavio] a foto {nome} falhou: {e.Message}");
            }
        }

        private void OnDestroy()
        {
            if (texturaFoto != null) { texturaFoto.Release(); Destroy(texturaFoto); }
            if (cameraFoto != null) Destroy(cameraFoto.gameObject);
        }

        private static IEnumerator Limpar()
        {
            yield return new WaitForSeconds(1f);
            yield return Resources.UnloadUnusedAssets();
            System.GC.Collect();
            yield return null;
        }

        /// <summary>Quanto os pés estão ABAIXO do piso do convés neste quadro (0 = em cima ou acima).</summary>
        private static float AbaixoDoPiso(JogadorControle jogador, NavioPirata navio)
        {
            if (navio == null || navio.Plataforma == null || !jogador.NaPlataforma) return 0f;
            Vector3 local = navio.Plataforma.Referencia.InverseTransformPoint(jogador.transform.position);
            if (!navio.Plataforma.PisoEm(local + Vector3.up * 0.4f, out float piso)) return 0f;
            return Mathf.Max(0f, piso - local.y);
        }

        private void Fim(StringBuilder rel, bool deuCerto)
        {
            mover = Vector2.zero;
            Directory.CreateDirectory(PastaLogs);
            File.WriteAllText(Path.Combine(PastaLogs, "prova-navio.txt"), rel.ToString(), new UTF8Encoding(false));
            Debug.Log("[ProvaNavio] " + rel.ToString().TrimEnd().Replace("\n", " | "));
            Terminar(deuCerto, rel.ToString().TrimEnd().Replace("\n", " | "));
        }
    }
}
