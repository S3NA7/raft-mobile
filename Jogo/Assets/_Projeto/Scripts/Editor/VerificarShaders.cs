using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Confere todos os shaders do projeto (pasta Assets) e escreve no log os erros e avisos
    /// no mesmo formato do Unity ("Shader error in 'nome': ...").
    ///
    /// Usado pelo ferramentas\compilar.ps1: sem isso, um shader que já foi importado com erro
    /// não repete o erro no log e a compilação pareceria limpa. Por isso cada shader é
    /// reimportado (o Unity compila de novo e escreve o erro no log). Precisa rodar COM placa
    /// de vídeo (sem -nographics), senão o Unity nem compila o código do shader.
    ///
    /// Limite: a importação compila só o que o editor usa no PC. Todas as variações para
    /// Android (Vulkan/OpenGL ES) só são compiladas no build do APK, e o log dele também é lido.
    /// </summary>
    public static class VerificarShaders
    {
        /// <summary>Marca escrita no fim, para o script saber que a conferência rodou de verdade.</summary>
        public const string MarcaFim = "[VerificarShaders] Conferidos:";

        // Chamado pelo terminal: Unity.exe -batchmode -quit -executeMethod Jogo.Ferramentas.VerificarShaders.Verificar
        public static void Verificar()
        {
            string[] guids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets" });
            int erros = 0;
            int avisos = 0;

            foreach (string guid in guids)
            {
                string caminho = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(caminho);
                if (shader == null) continue;

                foreach (ShaderMessage msg in ShaderUtil.GetShaderMessages(shader))
                {
                    bool ehErro = msg.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error;
                    if (ehErro) erros++;
                    else avisos++;
                    string tipo = ehErro ? "error" : "warning";
                    Debug.Log($"Shader {tipo} in '{shader.name}': {msg.message} at line {msg.line} (on {msg.platform})");
                }

                // Às vezes o shader tem erro sem mensagem detalhada.
                if (ShaderUtil.ShaderHasError(shader) && ShaderUtil.GetShaderMessageCount(shader) == 0)
                {
                    erros++;
                    Debug.Log($"Shader error in '{shader.name}': o shader tem erro, mas o Unity não deu detalhes ({caminho})");
                }
            }

            Debug.Log($"{MarcaFim} {guids.Length} shaders, {erros} erros, {avisos} avisos");
        }
    }
}
