/// <summary>
/// NKLI     : Nigiri - Messagepack default configuration
/// Copywrite: Abigail Sara Hocking of Newbury, 2020. 
/// Licence  : The Nigiri 'Bits and pieces' Licence. [v3]
/// </summary>

using UnityEngine;
using MessagePack;

public class VoxelSystemRegisterResolver
{
    static bool serializerRegistered = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize()
    {
        if (!serializerRegistered)
        {
            MessagePackSerializerOptions option = MessagePackSerializerOptions.Standard.WithResolver(NKLI.Nigiri.VoxelSystem.Resolvers.VoxelSystemResolver.Instance).WithCompression(MessagePackCompression.Lz4BlockArray);
            //MessagePackSerializerOptions option = MessagePackSerializerOptions.Standard.WithResolver(NKLI.Nigiri.VoxelSystem.Resolvers.VoxelSystemResolver.Instance);

            MessagePackSerializer.DefaultOptions = option;
            serializerRegistered = true;
        }
    }

#if UNITY_EDITOR


    [UnityEditor.InitializeOnLoadMethod]
    static void EditorInitialize()
    {
        Initialize();
    }

#endif
}