using Jogo.Construcao;
using Jogo.Mundo;
using UnityEngine;

namespace Jogo.Inimigos
{
    // Movimento e apresentação; vida, dano, estados e save ficam em Tubarao.cs.
    public partial class Tubarao
    {
        // ---------- Movimento ----------

        private Vector3 PontoDoCirculo()
        {
            float rad = angulo * Mathf.Deg2Rad;
            float raio = RaioAtual();
            Vector2 local = jangada.Limites.center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * raio;
            return ParaMundo(local);
        }

        private float RaioAtual()
        {
            float baseRaio = Mathf.Max(raioCirculo, GeometriaRotaTubarao.RaioPatrulha(jangada.Limites, nado.margemPatrulha));
            float raio = baseRaio + nado.variacaoRaio * (0.5f + 0.5f * Mathf.Sin(tempoNado * nado.frequenciaPatrulha));
            return Mathf.Max(0.5f, raio);
        }

        private float ProximoIntervaloTrocaSentido()
        {
            float minimo = Mathf.Max(0.5f, nado.intervaloTrocaSentido.x);
            float maximo = Mathf.Max(minimo, nado.intervaloTrocaSentido.y);
            return Random.Range(minimo, maximo);
        }

        private float LerVelocidadeJangada(float dt)
        {
            if (!buscouFlutuacao && jangada != null)
            {
                flutuacaoJangada = jangada.GetComponent<FlutuacaoJangada>();
                buscouFlutuacao = true;
            }
            if (flutuacaoJangada != null)
            {
                Vector3 vJangada = flutuacaoJangada.VelocidadeAtual;
                vJangada.y = 0f;
                return vJangada.magnitude;
            }
            if (jangada == null) return 0f;
            Vector3 atual = jangada.transform.position;
            float medida = 0f;
            if (temPosicaoJangadaAnterior)
            {
                Vector3 delta = atual - posicaoJangadaAnterior;
                delta.y = 0f;
                medida = delta.magnitude / dt;
            }
            posicaoJangadaAnterior = atual;
            temPosicaoJangadaAnterior = true;
            return medida;
        }

        private void SincronizarAngulo()
        {
            Vector2 local = ParaLocal(transform.position) - jangada.Limites.center;
            if (local.sqrMagnitude > 0.001f) angulo = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        }

        private void Patrulhar(float dt)
        {
            trocarSentidoEm -= dt;
            if (trocarSentidoEm <= 0f)
            {
                sentidoDesejado = -sentidoDesejado;
                trocarSentidoEm = ProximoIntervaloTrocaSentido();
            }
            sentido = Mathf.MoveTowards(sentido, sentidoDesejado, nado.suavidadeSentido * dt);
            float rapidez = Mathf.Max(0.1f, velocidade * (1f + nado.variacaoVelocidade
                * Mathf.Sin(tempoNado * nado.frequenciaPatrulha * 0.73f + 1.7f)));
            angulo = Mathf.Repeat(angulo + sentido * rapidez / RaioAtual() * Mathf.Rad2Deg * dt, 360f);
            MoverPara(PontoDoCirculo(), rapidez * 1.6f + velocidadeJangadaAtual, dt);
        }

        // Projeção horizontal da jangada: inclinar com a onda não muda a altura da rota.
        private Vector3 DireitaJangada()
        {
            Vector3 direita = jangada.transform.right;
            direita.y = 0f;
            return direita.sqrMagnitude > 0.0001f ? direita.normalized : Vector3.right;
        }

        private Vector2 ParaLocal(Vector3 mundo)
        {
            Vector3 delta = mundo - jangada.transform.position;
            Vector3 direita = DireitaJangada();
            Vector3 frente = Vector3.Cross(direita, Vector3.up);
            return new Vector2(Vector3.Dot(delta, direita), Vector3.Dot(delta, frente));
        }

        private Vector3 ParaMundo(Vector2 local)
        {
            Vector3 direita = DireitaJangada();
            return jangada.transform.position + direita * local.x + Vector3.Cross(direita, Vector3.up) * local.y;
        }

        private Vector3 DirecaoExterna()
        {
            Vector3 direita = DireitaJangada();
            return direita * ladoAtaque.x + Vector3.Cross(direita, Vector3.up) * ladoAtaque.y;
        }

        private Vector3 PontoDeAtaque()
        {
            Vector3 centro = jangada.PosicaoLocal(alvo);
            return ParaMundo(GeometriaRotaTubarao.PontoFora(new Vector2(centro.x, centro.z),
                ladoAtaque, jangada.TamanhoCelula, nado.afastamentoBoca));
        }

        private static float DistanciaQuadradaAoRetangulo(Rect r, Vector2 p)
        {
            float dx = p.x < r.xMin ? r.xMin - p.x : (p.x > r.xMax ? p.x - r.xMax : 0f);
            float dy = p.y < r.yMin ? r.yMin - p.y : (p.y > r.yMax ? p.y - r.yMax : 0f);
            return dx * dx + dy * dy;
        }

        /// <summary>Anda em direção ao destino (no plano) e devolve a distância restante depois do passo.</summary>
        private float MoverPara(Vector3 destino, float rapidez, float dt, float margem = -1f,
            bool orientar = true, float distanciaParada = 0f)
        {
            Vector3 diferenca = destino - transform.position;
            diferenca.y = 0f;
            float distancia = diferenca.magnitude;
            if (margem < 0f) margem = nado.margemCorpo;

            float avancoMaximo = Mathf.Max(0f, distancia - Mathf.Max(0f, distanciaParada));
            float passo = distancia > 0.001f ? Mathf.Min(avancoMaximo, Mathf.Max(0f, rapidez) * dt) : 0f;
            Vector3 direcao = distancia > 0.001f ? diferenca / distancia : Vector3.zero;
            Vector3 destinoEfetivo = avancoMaximo > 0.001f
                ? transform.position + direcao * avancoMaximo : transform.position;

            Rect limites = jangada.Limites;
            Vector2 inicioLocal = ParaLocal(transform.position);
            Vector2 fimLocal = ParaLocal(destinoEfetivo);
            bool cruza = GeometriaRotaTubarao.CruzaContorno(limites, inicioLocal, fimLocal, margem);
            if (cruza)
            {
                profundidadeDesejada = nado.profundidadeMergulho;
                if (passo > 0f)
                {
                    Vector2 proximoLocal = ParaLocal(transform.position + direcao * passo);
                    bool passoNoContorno = GeometriaRotaTubarao.CruzaContorno(limites, inicioLocal, proximoLocal, margem);
                    if (passoNoContorno)
                    {
                        float distInicioSq = DistanciaQuadradaAoRetangulo(limites, inicioLocal);
                        float distProximoSq = DistanciaQuadradaAoRetangulo(limites, proximoLocal);
                        bool foraEAfastando = distInicioSq > 0f && distProximoSq > distInicioSq
                            && !GeometriaRotaTubarao.CruzaContorno(limites, inicioLocal, proximoLocal, 0f);
                        if (!foraEAfastando && transform.position.y > AlturaMergulho(transform.position) + 0.05f)
                        {
                            // Desce ANTES de avançar para dentro ou mais perto do contorno.
                            if (orientar) OlharPara(diferenca, dt);
                            return float.PositiveInfinity;
                        }
                    }
                }
            }

            if (passo > 0f)
            {
                transform.position += direcao * passo;
                if (orientar) OlharPara(diferenca, dt);
                return distancia - passo;
            }
            if (distancia > 0.001f && orientar) OlharPara(diferenca, dt);
            return distancia;
        }

        private void OlharPara(Vector3 direcao, float dt)
        {
            direcao.y = 0f;
            if (direcao.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direcao),
                1f - Mathf.Exp(-nado.suavidadeDirecao * dt));
        }

        private float AlturaMergulho(Vector3 ponto) => AlturaMergulhoComAgua(AlturaAgua(ponto));

        private float AlturaMergulhoComAgua(float alturaAgua)
        {
            // Considera também o canto mais baixo quando a jangada está inclinada pela onda.
            Rect limites = jangada.Limites;
            Vector3 centro = jangada.CentroMundo;
            float baixo = centro.y - Mathf.Abs(jangada.transform.right.y) * limites.width * 0.5f
                - Mathf.Abs(jangada.transform.forward.y) * limites.height * 0.5f;
            return Mathf.Min(alturaAgua, baixo) - nado.profundidadeMergulho;
        }

        private float AjustarProfundidade(float dt)
        {
            Vector3 posicao = transform.position;
            float margem = estado == Estado.Cacando ? nado.margemCaca
                : (estado == Estado.Atacando || estado == Estado.IndoAtacar ? nado.margemInvestida : nado.margemCorpo);
            Vector2 local = ParaLocal(posicao);
            if (GeometriaRotaTubarao.CruzaContorno(jangada.Limites, local, local, margem))
                profundidadeDesejada = nado.profundidadeMergulho;
            float agua = AlturaAgua(posicao);
            float imersaoAlvo = profundidadeDesejada > profundidade ? agua - AlturaMergulhoComAgua(agua) : profundidade;
            float diferenca = imersaoAlvo - imersaoAtual;
            // Suaviza a imersão, não a onda: a barbatana acompanha a superfície sem atraso.
            imersaoAtual = Mathf.MoveTowards(imersaoAtual, imersaoAlvo, nado.velocidadeVertical * dt);
            posicao.y = agua - imersaoAtual;
            transform.position = posicao;
            float inclinacao = Mathf.Abs(diferenca) < 0.15f ? 0f
                : diferenca > 0f ? nado.inclinacaoMergulho : -nado.inclinacaoSubida;
            inclinacaoVertical = Mathf.Lerp(inclinacaoVertical, inclinacao, 1f - Mathf.Exp(-nado.suavidadeCorpo * dt));
            return agua;
        }

        private bool JogadorNadandoPerto(float distancia)
        {
            if (jogador == null || !jogador.Nadando) return false;
            Vector3 diferenca = jogador.transform.position - transform.position;
            diferenca.y = 0f;
            return diferenca.magnitude < distancia;
        }

        private static float AlturaAgua(Vector3 ponto) => Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(ponto) : 0f;

        // ---------- Visual ----------

        private void MontarVisual()
        {
            corpo = new GameObject("Corpo").transform;
            corpo.SetParent(transform, false);

            // O modelo do Blender permanece intacto, sem ossos nem Animator.
            var modelo = Resources.Load<GameObject>("Modelos/Personagens/Tubarao");
            if (modelo != null)
            {
                GameObject novo = Instantiate(modelo, corpo, false);
                foreach (MeshRenderer desenho in novo.GetComponentsInChildren<MeshRenderer>())
                {
                    partes.Add(desenho);
                    Material material = desenho.sharedMaterial;
                    coresOriginais.Add(material != null && material.HasProperty(IdCor)
                        ? material.GetColor(IdCor) : Color.white);
                }
                return;
            }

            Debug.LogError("Tubarão: falta Resources/Modelos/Personagens/Tubarao. Rode MontarPersonagens.Montar no editor.", this);
        }

        private void MontarRastro()
        {
            Material material = Resources.Load<Material>("Efeitos/RastroTubarao");
            if (material == null)
            {
                Debug.LogWarning("Tubarão: falta Resources/Efeitos/RastroTubarao. Rode MontarPersonagens.MontarRastroTubarao no editor.", this);
                return;
            }
            var objeto = new GameObject("Rastro da barbatana");
            objeto.transform.SetParent(transform, false);
            rastro = objeto.AddComponent<TrailRenderer>();
            rastro.sharedMaterial = material;
            rastro.time = nado.duracaoRastro;
            rastro.minVertexDistance = nado.passoRastro;
            rastro.startWidth = nado.larguraRastro;
            rastro.endWidth = 0f;
            rastro.startColor = Color.white;
            rastro.endColor = new Color(1f, 1f, 1f, 0f);
            rastro.alignment = LineAlignment.TransformZ;
            rastro.numCornerVertices = 1;
            rastro.numCapVertices = 1;
            rastro.generateLightingData = false;
            rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rastro.receiveShadows = false;
            rastro.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            rastro.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            rastro.emitting = false;
        }

        private void LimparRastro()
        {
            if (rastro == null) return;
            rastro.emitting = false;
            rastro.Clear();
        }

        private void AplicarPropriedadesShader(float intensidade)
        {
            blocoPiscar.SetFloat(IdFase, faseOndulacao);
            blocoPiscar.SetFloat(IdIntensidade, intensidade);
            Color corPiscar = new Color(1f, 0.45f, 0.45f);
            for (int i = 0; i < partes.Count; i++)
            {
                // O piscar nunca limpa a fase: mesmo MPB durante todo o nado.
                blocoPiscar.SetColor(IdCor, piscar > 0f ? corPiscar : coresOriginais[i]);
                partes[i].SetPropertyBlock(blocoPiscar);
            }
        }

        private void AnimarNado(float dt, float aguaAtual)
        {
            float velocidadeOndulacao = estado == Estado.Atacando
                ? Mathf.Max(velocidadeAtual, nado.velocidadeMinimaAtacando)
                : velocidadeAtual;
            faseOndulacao = Mathf.Repeat(faseOndulacao + velocidadeOndulacao * nado.fasePorMetro * dt, Mathf.PI * 2f);
            float intensidade = Mathf.Lerp(nado.intensidadeParado, nado.intensidadeRapido,
                Mathf.Clamp01(velocidadeOndulacao / Mathf.Max(0.1f, velocidadeAtaque * nado.multiplicadorFuga)));
            piscar = Mathf.Max(0f, piscar - dt);
            AplicarPropriedadesShader(intensidade);

            Vector3 ponto = transform.position;
            float acompanharOnda = 1f - Mathf.InverseLerp(profundidade,
                Mathf.Max(profundidade + 0.01f, nado.profundidadeMergulho), aguaAtual - ponto.y);
            Quaternion ondinha = Quaternion.identity;
            float gradX = 0f;
            float gradZ = 0f;
            if (acompanharOnda > 0.001f)
            {
                float passo = Mathf.Max(0.05f, nado.distanciaAmostraOnda);
                float invDuploPasso = 0.5f / passo;
                gradX = (AlturaAgua(ponto + Vector3.right * passo) - AlturaAgua(ponto - Vector3.right * passo)) * invDuploPasso;
                gradZ = (AlturaAgua(ponto + Vector3.forward * passo) - AlturaAgua(ponto - Vector3.forward * passo)) * invDuploPasso;
                Vector3 normal = new Vector3(-gradX, 1f, -gradZ).normalized;
                normal = Vector3.Slerp(Vector3.up, normal, acompanharOnda);
                ondinha = Quaternion.FromToRotation(Vector3.up, transform.InverseTransformDirection(normal));
            }
            float forcaMordida = estado == Estado.Atacando
                ? Mathf.Clamp01(sacudida / Mathf.Max(0.01f, nado.duracaoSacudida)) : 0f;
            float balanco = Mathf.Sin(tempoNado * nado.frequenciaSacudida) * forcaMordida;
            corpo.localPosition = new Vector3(balanco * nado.deslocamentoSacudida, 0f,
                Mathf.Sin(tempoNado * nado.frequenciaSacudida * 1.7f) * forcaMordida * nado.avancoSacudida);
            corpo.localRotation = ondinha * Quaternion.Euler(inclinacaoVertical,
                balanco * nado.giroSacudida, inclinacaoCurva);
            AtualizarRastro(ponto, aguaAtual, gradX, gradZ);
        }

        private void AtualizarRastro(Vector3 origemAgua, float aguaOrigem, float gradX, float gradZ)
        {
            if (rastro == null) return;
            if (profundidadeDesejada > profundidade || velocidadeAtual <= 0.1f)
            {
                rastro.emitting = false;
                return;
            }
            Vector3 ponta = corpo.TransformPoint(new Vector3(0f, nado.alturaPontaBarbatana, nado.posicaoZBarbatana));
            Vector3 baseBarbatana = corpo.TransformPoint(new Vector3(0f, 0f, nado.posicaoZBarbatana));
            float aguaPonta = aguaOrigem + gradX * (ponta.x - origemAgua.x) + gradZ * (ponta.z - origemAgua.z);
            bool naSuperficie = ponta.y > aguaPonta && baseBarbatana.y < aguaPonta;
            Vector3 atras = corpo.TransformPoint(new Vector3(0f, 0f, nado.posicaoZRastro));
            atras.y = aguaOrigem + gradX * (atras.x - origemAgua.x) + gradZ * (atras.z - origemAgua.z) + 0.025f;
            // O eixo Z do rastro aponta para cima: a faixa fica deitada sobre a água.
            rastro.transform.SetPositionAndRotation(atras, Quaternion.LookRotation(Vector3.up, transform.forward));
            rastro.emitting = naSuperficie;
        }
    }
}
