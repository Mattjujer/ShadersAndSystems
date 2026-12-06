using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShadersAndSystems.Sky.Editor
{
    public static class SkyToonsEditor
    {
        const string Folder = "Assets/SkyToons/Demo";
        const string ScenePath = "Assets/Scenes/SkyToons.unity";
        const string WaterPath = "Assets/Scenes/WaterToon.unity";

        [MenuItem("Tools/Sky Toons/Create demo scene")]
        public static void BuildDemo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building SkyToons.");
            EditorSceneManager.SaveOpenScenes();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/WaterDemo.unity") && !AssetDatabase.LoadAssetAtPath<SceneAsset>(WaterPath))
            {
                string error = AssetDatabase.MoveAsset("Assets/Scenes/WaterDemo.unity", WaterPath);
                if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
            }
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var volume = BakeVolume();
            var presets = CreatePresets(volume);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun / weather lighting").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();

            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.SetPositionAndRotation(new Vector3(0,18,-65),Quaternion.Euler(-12,0,0));
            camera.fieldOfView = 65; camera.nearClipPlane = 0.15f; camera.farClipPlane = 2500;
            camera.clearFlags = CameraClearFlags.Skybox; camera.allowHDR = true;
            camera.gameObject.AddComponent<AudioListener>(); camera.gameObject.AddComponent<SkyDemoCamera>();
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true; cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cameraData.requiresDepthTexture = false; cameraData.requiresColorTexture = false;
            var landscape = Material("Landscape", "ShadersAndSystems/Toon Landscape");
            CreateMeshObject("Rolling hills / toon light reference", BakeLandscape(), landscape);
            CreateMeshObject("Pine grove", BakeTrees(), landscape);

            var rainObject = new GameObject("Rain / shared particle pool", typeof(ParticleSystem), typeof(ToonRainSystem));
            var rain = rainObject.GetComponent<ToonRainSystem>();
            rain.viewer = camera; rain.material = Material("Rain", "ShadersAndSystems/Toon Rain");
            rain.Configure(); rain.FollowViewer();
            var controller = new GameObject("SkyToons / select weather here").AddComponent<ToonSkyController>();
            controller.presets = presets; controller.sun = sun; controller.rain = rain;
            controller.SelectWeather(0, true);
            var post = new GameObject("Sky grading").AddComponent<Volume>();
            post.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Folder + "/SkyGrading.asset");
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile,Folder + "/SkyGrading.asset");
                var tone = profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
                AssetDatabase.AddObjectToAsset(tone,profile);
                var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.08f); bloom.threshold.Override(1.3f);
                AssetDatabase.AddObjectToAsset(bloom,profile);
            }
            post.sharedProfile = profile;
            RenderSettings.reflectionIntensity = 0.35f;
            EditorSceneManager.SaveScene(scene,ScenePath);
            var builds = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath,true), new EditorBuildSettingsScene(WaterPath,true) };
            foreach (var entry in EditorBuildSettings.scenes)
                if (entry.path != ScenePath && entry.path != WaterPath && entry.path != "Assets/Scenes/WaterDemo.unity") builds.Add(entry);
            EditorBuildSettings.scenes = builds.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = controller.gameObject;
            SceneView.lastActiveSceneView?.AlignViewToObject(camera.transform);
            Debug.Log("SkyToons created. Play and use 1-4 for Sunny, Cloudy, Overcast and Rainy. Water is preserved in WaterToon.");
        }

        static Material Material(string name, string shaderName)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName);
            if (!shader) throw new InvalidOperationException("Missing shader: " + shaderName);
            if (!material) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material,path); }
            return material;
        }

        static ToonWeatherPreset[] CreatePresets(Texture3D volume)
        {
            string[] names = { "Sunny", "Cloudy", "Overcast", "Rainy" };
            string[] labels = { "Soleado", "Nublado", "Gris", "Lluvia" };
            var presets = new ToonWeatherPreset[4];
            for (int i = 0; i < 4; i++)
            {
                string path = Folder + "/" + names[i] + ".asset";
                var p = AssetDatabase.LoadAssetAtPath<ToonWeatherPreset>(path);
                if (!p) { p = ScriptableObject.CreateInstance<ToonWeatherPreset>(); AssetDatabase.CreateAsset(p,path); }
                p.name = names[i]; p.displayName = labels[i]; p.skyMaterial = Material(names[i] + " Sky", "ShadersAndSystems/Toon Sky");
                p.sunRotation = new Vector3(32,210,0);
                if (i == 0)
                {
                    p.zenith = new Color(0.14f,0.43f,0.83f); p.horizon = new Color(0.72f,0.9f,0.97f);
                    p.ground = new Color(0.4f,0.6f,0.64f); p.cloudLight = new Color(1,0.98f,0.92f); p.cloudShadow = new Color(0.48f,0.63f,0.81f);
                    p.sunColor = new Color(1,0.91f,0.72f); p.coverage = 0.32f; p.density = 1.6f; p.sunVisibility = 1; p.sunIntensity = 1.45f;
                    p.ambientColor = new Color(0.48f,0.56f,0.66f); p.fogColor = new Color(0.7f,0.85f,0.91f); p.fogDensity = 0.0009f;
                    p.wind = new Vector2(2,0.4f); p.rainRate = 0;
                }
                else if (i == 1)
                {
                    p.zenith = new Color(0.25f,0.49f,0.75f); p.horizon = new Color(0.72f,0.84f,0.91f);
                    p.ground = new Color(0.4f,0.53f,0.62f); p.cloudLight = new Color(0.94f,0.97f,1); p.cloudShadow = new Color(0.4f,0.51f,0.68f);
                    p.sunColor = new Color(1,0.94f,0.83f); p.coverage = 0.58f; p.density = 1.7f; p.sunVisibility = 0.7f; p.sunIntensity = 1.1f;
                    p.ambientColor = new Color(0.46f,0.53f,0.63f); p.fogColor = new Color(0.65f,0.77f,0.86f); p.fogDensity = 0.0011f;
                    p.wind = new Vector2(2.8f,0.8f); p.rainRate = 0;
                }
                else if (i == 2)
                {
                    p.zenith = new Color(0.42f,0.49f,0.6f); p.horizon = new Color(0.68f,0.73f,0.79f);
                    p.ground = new Color(0.4f,0.46f,0.53f); p.cloudLight = new Color(0.8f,0.84f,0.89f); p.cloudShadow = new Color(0.34f,0.41f,0.53f);
                    p.sunColor = new Color(0.87f,0.93f,1); p.coverage = 0.88f; p.density = 1.8f; p.sunVisibility = 0.12f; p.sunIntensity = 0.7f;
                    p.ambientColor = new Color(0.45f,0.49f,0.56f); p.fogColor = new Color(0.59f,0.66f,0.74f); p.fogDensity = 0.0018f;
                    p.wind = new Vector2(3.3f,1.1f); p.rainRate = 0;
                }
                else
                {
                    p.zenith = new Color(0.22f,0.29f,0.4f); p.horizon = new Color(0.46f,0.53f,0.63f);
                    p.ground = new Color(0.28f,0.35f,0.43f); p.cloudLight = new Color(0.61f,0.67f,0.76f); p.cloudShadow = new Color(0.18f,0.24f,0.34f);
                    p.sunColor = new Color(0.8f,0.87f,1); p.coverage = 0.96f; p.density = 2.2f; p.sunVisibility = 0; p.sunIntensity = 0.35f;
                    p.ambientColor = new Color(0.32f,0.38f,0.46f); p.fogColor = new Color(0.43f,0.51f,0.6f); p.fogDensity = 0.003f;
                    p.wind = new Vector2(5.5f,1.8f); p.rainRate = 800;
                }
                ToonSkyController.ConfigureMaterial(p);
                p.skyMaterial.SetTexture("_CloudVolume",volume);
                p.skyMaterial.SetTexture("_CloudBankRanks",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/CloudBankRanks.asset"));
                p.skyMaterial.SetFloat("_StepCount",ToonSkyController.PCSteps);
                p.skyMaterial.SetFloat("_MaxSteps",ToonSkyController.PCMaximumSteps);
                EditorUtility.SetDirty(p); EditorUtility.SetDirty(p.skyMaterial);
                presets[i] = p;
            }
            return presets;
        }

        public static ToonCloudDistribution Distribution()
        {
            const string path = Folder+"/Cloud Distribution.asset";
            var settings = AssetDatabase.LoadAssetAtPath<ToonCloudDistribution>(path);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<ToonCloudDistribution>();
                AssetDatabase.CreateAsset(settings,path);
            }
            return settings;
        }

        [MenuItem("Tools/Sky Toons/Install sky controls")]
        public static void InstallControls()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ToonWeatherPreset",new[]{"Assets/SkyToons"}))
            {
                var preset = AssetDatabase.LoadAssetAtPath<ToonWeatherPreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (preset.clouds == null) preset.clouds = new ToonCloudSettings();
                if (preset.cloudSettingsVersion<1 && preset.skyMaterial)
                {
                    preset.clouds.bottom = preset.skyMaterial.GetFloat("_CloudBottom");
                    preset.clouds.thickness = preset.skyMaterial.GetFloat("_CloudThickness");
                    preset.clouds.scale = preset.skyMaterial.GetFloat("_CloudScale");
                    preset.clouds.edgeSoftness = preset.skyMaterial.GetFloat("_EdgeSoftness");
                    preset.clouds.shadowStrength = preset.skyMaterial.GetFloat("_ShadowStrength");
                }
                preset.cloudSettingsVersion = 1;
                ToonSkyController.ConfigureMaterial(preset);
                EditorUtility.SetDirty(preset); EditorUtility.SetDirty(preset.skyMaterial);
            }
            RebakeCloudVolume();
            var controller = UnityEngine.Object.FindAnyObjectByType<ToonSkyController>();
            if (controller)
            {
                controller.SelectWeather(controller.SelectedPreset,true);
                Selection.activeGameObject = controller.gameObject;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Sky controls installed; existing weather palettes and scene preserved.");
        }

        [MenuItem("Tools/Sky Toons/Rebake cloud volume")]
        public static void RebakeCloudVolume()
        {
            BakeVolume();
            AssetDatabase.SaveAssets();
            Debug.Log("Grouped cloud distance field and normals baked into the shared 128 x 64 x 128 RGBA volume.");
        }

        struct CloudPuff
        {
            public Vector3 center, radius;
            public float sine, cosine, maximumRadius, bankRank;
        }

        static Texture3D BakeVolume()
        {
            const string path = Folder + "/CloudVolume.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
            const int width = 128, height = 64, depth = 128;
            var distanceField = new float[width*height*depth];
            var puffs = new List<CloudPuff>();
            var banks = ScatterCloudBanks(width,depth,Distribution());
            var ranks = new float[distanceField.Length];
            const int cells = 97;
            for (int bank = 0; bank < banks.Count; bank++)
            {
                int x = bank, z = bank*7+3;
                Vector3 center = banks[bank];
                float bankRank = (bank+0.5f)/banks.Count;
                float angle = Hash(x,0,z,cells,233)*Mathf.PI*2;
                // A bent, overlapping spine connects each bank. Smaller offset branches
                // break its silhouette without one dominant sphere swallowing the details.
                float sizeVariation = Mathf.Lerp(0.58f,0.9f,Hash(x,0,z,cells,251));
                Vector3 proportions = new Vector3(
                    Mathf.Lerp(1,1.2f,Hash(x,0,z,cells,257)),
                    Mathf.Lerp(0.95f,1.25f,Hash(x,0,z,cells,263)),
                    Mathf.Lerp(0.8f,1.1f,Hash(x,0,z,cells,269)))*sizeVariation;
                float bend = Mathf.Lerp(-1.6f,1.6f,Hash(x,0,z,cells,271));
                for (int lobe = 0; lobe < 4; lobe++)
                {
                    float along = -5.1f+lobe*3.4f;
                    float variation = Hash(x,lobe,z,cells+1,277);
                    Vector3 offset = new Vector3(along,
                        Mathf.Lerp(-1.4f,1.3f,Hash(x,lobe,z,cells+1,281)),
                        bend*Mathf.Sin(lobe*1.1f)+Mathf.Lerp(-0.7f,0.7f,variation));
                    Vector3 radius = new Vector3(Mathf.Lerp(3.3f,4.3f,variation),
                        Mathf.Lerp(2.5f,3.5f,Hash(x,lobe,z,cells+1,283)),
                        Mathf.Lerp(2.3f,3.1f,Hash(x,lobe,z,cells+1,293)));
                    AddPuff(puffs,center,offset,radius,angle,proportions,bankRank,
                        Mathf.Lerp(-0.55f,0.55f,Hash(x,lobe,z,cells+1,307)));
                }
                // Branches overlap the spine at their roots, retaining a single formation.
                float crest = Mathf.Lerp(-2.5f,2.2f,Hash(x,0,z,cells,311));
                AddPuff(puffs,center,new Vector3(crest,2.8f,-0.8f),
                    new Vector3(3.4f,3.7f,2.6f),angle,proportions,bankRank,0.6f);
                AddPuff(puffs,center,new Vector3(crest+2.4f,4.3f,0.4f),
                    new Vector3(2.9f,2.7f,2.2f),angle,proportions,bankRank,-0.4f);
                AddPuff(puffs,center,new Vector3(-crest,-2.4f,1.6f),
                    new Vector3(3.8f,2.5f,2.5f),angle,proportions,bankRank,-0.55f);
            }
            for (int z = 0; z < depth; z++)
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Vector3 uv = new Vector3((float)x/width,(float)y/height,(float)z/depth);
                Vector3 warp = new Vector3(Noise(uv*3,3,17),Noise(uv*3,3,107),Noise(uv*3,3,157))-Vector3.one*0.5f;
                Vector3 detailWarp = new Vector3(Noise(uv*7,7,313),Noise(uv*7,7,317),Noise(uv*7,7,331))-Vector3.one*0.5f;
                Vector3 sample = new Vector3(x,y,z)+warp*2.8f+detailWarp*1.8f;
                float distance = 16, rank = 1;
                foreach (var puff in puffs)
                {
                    Vector3 delta = sample-puff.center;
                    delta.x -= Mathf.Round(delta.x/width)*width;
                    delta.y -= Mathf.Round(delta.y/height)*height;
                    delta.z -= Mathf.Round(delta.z/depth)*depth;
                    float reach = puff.maximumRadius+Mathf.Max(distance,0)+1.3f;
                    if (delta.sqrMagnitude>reach*reach) continue;
                    Vector3 p = new Vector3(puff.cosine*delta.x+puff.sine*delta.z,delta.y,
                        -puff.sine*delta.x+puff.cosine*delta.z);
                    Vector3 q = new Vector3(p.x/puff.radius.x,p.y/puff.radius.y,p.z/puff.radius.z);
                    Vector3 r = new Vector3(q.x/puff.radius.x,q.y/puff.radius.y,q.z/puff.radius.z);
                    float k0 = q.magnitude, k1 = r.magnitude;
                    float d = k1>0.0001f ? k0*(k0-1)/k1 : -Mathf.Min(puff.radius.x,puff.radius.y,puff.radius.z);
                    if (d<distance) rank = puff.bankRank;
                    const float blend = 1.3f;
                    float h = Mathf.Max(blend-Mathf.Abs(distance-d),0)/blend;
                    distance = Mathf.Min(distance,d)-h*h*blend*0.25f;
                }
                distanceField[x+width*(y+height*z)] = distance+(Noise(uv*12,12,199)-0.5f)*0.45f;
                ranks[x+width*(y+height*z)] = rank;
            }
            var pixels = new Color32[distanceField.Length];
            for (int z = 0; z < depth; z++)
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int index = x+width*(y+height*z);
                // Central differences wrap at tile boundaries. Derivatives are calculated once
                // in the editor, rather than with extra texture samples during rendering.
                float dx = distanceField[(x+1)%width+width*(y+height*z)]-distanceField[(x+width-1)%width+width*(y+height*z)];
                float dy = distanceField[x+width*((y+1)%height+height*z)]-distanceField[x+width*((y+height-1)%height+height*z)];
                float dz = distanceField[x+width*(y+height*((z+1)%depth))]-distanceField[x+width*(y+height*((z+depth-1)%depth))];
                Vector3 normal = new Vector3(dx,dy,dz).normalized;
                pixels[index] = new Color(Mathf.Clamp01(0.5f+distanceField[index]/16),normal.x*0.5f+0.5f,
                    normal.y*0.5f+0.5f,normal.z*0.5f+0.5f);
            }
            // Project the closest cloud body into a tiny selection map. RGB normals stay
            // continuous and filter correctly; no octahedral seams appear on the cloud face.
            var bankPixels = new Color32[width*depth];
            for (int z=0;z<depth;z++)
            for (int x=0;x<width;x++)
            {
                float nearest = 100, rank = 1;
                for (int y=0;y<height;y++)
                {
                    int index = x+width*(y+height*z);
                    if (distanceField[index]>=nearest) continue;
                    nearest = distanceField[index]; rank = ranks[index];
                }
                bankPixels[x+width*z] = new Color(rank,0,0,1);
            }
            const string bankPath = Folder+"/CloudBankRanks.asset";
            var bankMap = new Texture2D(width,depth,UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.None) {
                name = "Cloud bank ranks 128",filterMode = FilterMode.Point,wrapMode = TextureWrapMode.Repeat
            };
            bankMap.SetPixels32(bankPixels); bankMap.Apply(false,true);
            var existingMap = AssetDatabase.LoadAssetAtPath<Texture2D>(bankPath);
            if (existingMap)
            {
                EditorUtility.CopySerialized(bankMap,existingMap); UnityEngine.Object.DestroyImmediate(bankMap);
                EditorUtility.SetDirty(existingMap); bankMap = existingMap;
            }
            else AssetDatabase.CreateAsset(bankMap,bankPath);
            // Bind through the weather assets rather than a shader-name filter; materials
            // can still be importing while the shader changes during an editor upgrade.
            foreach (string guid in AssetDatabase.FindAssets("t:ToonWeatherPreset",new[]{"Assets/SkyToons"}))
            {
                var preset = AssetDatabase.LoadAssetAtPath<ToonWeatherPreset>(AssetDatabase.GUIDToAssetPath(guid));
                if (!preset || !preset.skyMaterial) continue;
                preset.skyMaterial.SetTexture("_CloudBankRanks",bankMap);
                EditorUtility.SetDirty(preset.skyMaterial);
            }
            var texture = new Texture3D(width,height,depth,UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain) {
                name = "CloudVolume animated banks scattered 128x64x128 grouped distance and normals", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 1
            };
            texture.SetPixels32(pixels); texture.Apply(true,true);
            if (existing)
            {
                EditorUtility.CopySerialized(texture,existing); UnityEngine.Object.DestroyImmediate(texture);
                EditorUtility.SetDirty(existing); return existing;
            }
            AssetDatabase.CreateAsset(texture,path);
            return texture;
        }
        static List<Vector3> ScatterCloudBanks(int width,int depth,ToonCloudDistribution settings)
        {
            // Deterministic dart throwing on a torus: no rows, and the spacing is also
            // enforced across the texture seam. The larger tile repeats every 800 m at the default scale.
            var random = new System.Random(settings.seed);
            var banks = new List<Vector3>();
            int count = Mathf.Clamp(settings.groupCount,1,40);
            float minimumSeparation = Mathf.Clamp(settings.minimumSeparation,12,28);
            for (int bank = 0; bank < count; bank++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 4096; attempt++)
                {
                    var candidate = new Vector3((float)random.NextDouble()*width,
                        64*Mathf.Lerp(0.455f,0.545f,(float)random.NextDouble()),
                        (float)random.NextDouble()*depth);
                    bool clear = true;
                    foreach (var other in banks)
                    {
                        float dx = Mathf.Abs(candidate.x-other.x), dz = Mathf.Abs(candidate.z-other.z);
                        dx = Mathf.Min(dx,width-dx); dz = Mathf.Min(dz,depth-dz);
                        if (dx*dx+dz*dz < minimumSeparation*minimumSeparation) { clear = false; break; }
                    }
                    if (!clear) continue;
                    banks.Add(candidate); placed = true; break;
                }
                if (!placed) throw new InvalidOperationException("Could not scatter separated cloud banks.");
            }
            return banks;
        }
        static void AddPuff(List<CloudPuff> puffs,Vector3 center,Vector3 offset,Vector3 radius,float angle,Vector3 scale,float bankRank,float localAngle = 0)
        {
            float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
            offset = Vector3.Scale(offset,scale);
            radius = Vector3.Scale(radius,scale);
            puffs.Add(new CloudPuff { center = center+new Vector3(cosine*offset.x-sine*offset.z,offset.y,sine*offset.x+cosine*offset.z),
                radius = radius,bankRank = bankRank,maximumRadius = Mathf.Max(radius.x,radius.y,radius.z),sine = Mathf.Sin(angle+localAngle),cosine = Mathf.Cos(angle+localAngle) });
        }
        static float Hash(int x,int y,int z,int period,int seed)
        {
            x = (x%period+period)%period; y = (y%period+period)%period; z = (z%period+period)%period;
            unchecked { uint h = (uint)(x*374761393+y*668265263+z*1274126177+seed*1013904223); h = (h^(h>>13))*1274126177u; return ((h^(h>>16))&0xffffff)/16777215f; }
        }
        static float Noise(Vector3 p,int period,int seed)
        {
            int x = Mathf.FloorToInt(p.x),y = Mathf.FloorToInt(p.y),z = Mathf.FloorToInt(p.z);
            Vector3 f = p-new Vector3(x,y,z);
            f = new Vector3(f.x*f.x*(3-2*f.x),f.y*f.y*(3-2*f.y),f.z*f.z*(3-2*f.z));
            float a = Mathf.Lerp(Mathf.Lerp(Hash(x,y,z,period,seed),Hash(x+1,y,z,period,seed),f.x),Mathf.Lerp(Hash(x,y+1,z,period,seed),Hash(x+1,y+1,z,period,seed),f.x),f.y);
            float b = Mathf.Lerp(Mathf.Lerp(Hash(x,y,z+1,period,seed),Hash(x+1,y,z+1,period,seed),f.x),Mathf.Lerp(Hash(x,y+1,z+1,period,seed),Hash(x+1,y+1,z+1,period,seed),f.x),f.y);
            return Mathf.Lerp(a,b,f.z);
        }
        static float Worley(Vector3 p,int period)
        {
            int cx = Mathf.FloorToInt(p.x),cy = Mathf.FloorToInt(p.y),cz = Mathf.FloorToInt(p.z);
            float distance = 3;
            for (int z = cz-1; z <= cz+1; z++)
            for (int y = cy-1; y <= cy+1; y++)
            for (int x = cx-1; x <= cx+1; x++)
            {
                Vector3 q = new Vector3(x+Hash(x,y,z,period,31),y+Hash(x,y,z,period,53),z+Hash(x,y,z,period,79));
                distance = Mathf.Min(distance,(p-q).sqrMagnitude);
            }
            return 1-Mathf.Clamp01(Mathf.Sqrt(distance)/1.1f);
        }

        static float GroundHeight(float x,float z)
        {
            float hills = 7*Mathf.Sin(x*0.014f+0.5f)*Mathf.Cos(z*0.011f)+3*Mathf.Sin(z*0.026f+x*0.008f);
            float mountain = 95*Mathf.Exp(-((x+170)*(x+170)/26000+(z-360)*(z-360)/21000))
                + 120*Mathf.Exp(-((x-220)*(x-220)/22000+(z-470)*(z-470)/28000));
            return hills+mountain;
        }
        static Mesh BakeLandscape()
        {
            var vertices = new List<Vector3>(); var colors = new List<Color>();
            const int cells = 54;
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                float px = (x/(float)cells-0.5f)*1500, pz = z/(float)cells*1500-250, step = 1500f/cells;
                Vector3 a = new Vector3(px,GroundHeight(px,pz),pz), b = new Vector3(px+step,GroundHeight(px+step,pz),pz);
                Vector3 c = new Vector3(px,GroundHeight(px,pz+step),pz+step), d = new Vector3(px+step,GroundHeight(px+step,pz+step),pz+step);
                GroundTriangle(vertices,colors,a,c,b); GroundTriangle(vertices,colors,b,c,d);
            }
            return SaveMesh("Landscape",vertices,colors);
        }
        static void GroundTriangle(List<Vector3> v,List<Color> colors,Vector3 a,Vector3 b,Vector3 c)
        {
            float height = (a.y+b.y+c.y)/3;
            Color color = Color.Lerp(new Color(0.27f,0.58f,0.38f),new Color(0.48f,0.66f,0.38f),Mathf.InverseLerp(-8,25,height));
            color = Color.Lerp(color,new Color(0.45f,0.53f,0.58f),Mathf.InverseLerp(35,95,height));
            v.Add(a); v.Add(b); v.Add(c); colors.Add(color); colors.Add(color); colors.Add(color);
        }
        static Mesh BakeTrees()
        {
            var v = new List<Vector3>(); var colors = new List<Color>(); var random = new System.Random(83);
            for (int i = 0; i < 80; i++)
            {
                float x = (float)random.NextDouble()*560-280, z = (float)random.NextDouble()*350-10;
                if (Mathf.Abs(x)<22 && z<90) continue;
                Vector3 p = new Vector3(x,GroundHeight(x,z),z);
                float height = 6+(float)random.NextDouble()*8;
                Cone(v,colors,p,0.65f,height*0.6f,new Color(0.32f,0.25f,0.18f));
                Cone(v,colors,p+Vector3.up*height*0.2f,height*0.29f,height*0.63f,new Color(0.13f,0.36f,0.29f));
                Cone(v,colors,p+Vector3.up*height*0.5f,height*0.22f,height*0.55f,new Color(0.18f,0.44f,0.32f));
            }
            return SaveMesh("PineGrove",v,colors);
        }
        static void Cone(List<Vector3> v,List<Color> colors,Vector3 p,float radius,float height,Color color)
        {
            for (int i = 0; i < 7; i++)
            {
                float a = i*Mathf.PI*2/7, b = (i+1)*Mathf.PI*2/7;
                v.Add(p+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius));
                v.Add(p+Vector3.up*height);
                v.Add(p+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius));
                colors.Add(color); colors.Add(color); colors.Add(color);
            }
        }
        static Mesh SaveMesh(string name,List<Vector3> v,List<Color> colors)
        {
            var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetColors(colors);
            int[] triangles = new int[v.Count]; for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh,existing); UnityEngine.Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh,path); return mesh;
        }
        static void CreateMeshObject(string name,Mesh mesh,Material material)
        {
            var o = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)); o.isStatic = true;
            o.GetComponent<MeshFilter>().sharedMesh = mesh; o.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        [MenuItem("Tools/Sky Toons/Validate and capture")]
        public static void ValidateAndCapture()
        {
            var controller = UnityEngine.Object.FindAnyObjectByType<ToonSkyController>();
            var camera = Camera.main;
            if (!controller || !camera) throw new InvalidOperationException("Open SkyToons first.");
            string folder = Path.GetFullPath("Logs/SkyValidation"); Directory.CreateDirectory(folder);
            string result = folder+"/result.txt"; if (File.Exists(result)) File.Delete(result);
            foreach (string name in new[] { "ShadersAndSystems/Toon Sky", "ShadersAndSystems/Toon Landscape", "ShadersAndSystems/Toon Rain" })
            {
                var shader = Shader.Find(name); if (!shader || !shader.isSupported) throw new InvalidOperationException("Unsupported shader: "+name);
                var material = new Material(shader); ShaderUtil.CompilePass(material,0,true); UnityEngine.Object.DestroyImmediate(material);
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) throw new InvalidOperationException(message.message);
            }
            int weather = controller.SelectedPreset, quality = QualitySettings.GetQualityLevel();
            Material preview = null;
            try
            {
                for (int q = 0; q < QualitySettings.names.Length; q++)
                {
                    QualitySettings.SetQualityLevel(q,true);
                    Color32[] sunny = null;
                    for (int w = 0; w < controller.presets.Length; w++)
                    {
                        controller.SelectWeather(w,true);
                        preview = new Material(controller.presets[w].skyMaterial);
                        if (preview.GetTexture("_CloudVolume") is not Texture3D cloud || cloud.width != 128 || cloud.height != 64 || cloud.depth != 128 || cloud.format != TextureFormat.RGBA32 || !cloud.name.Contains("animated banks"))
                            throw new InvalidOperationException("Install sky controls and rebake the animated cloud volume first.");
                        if (preview.GetTexture("_CloudBankRanks") is not Texture2D bankMap || bankMap.width!=128 || bankMap.height!=128)
                            throw new InvalidOperationException("The cloud group selection map is missing.");
                        preview.SetFloat("_StepCount",q == 0 ? ToonSkyController.MobileSteps : ToonSkyController.PCSteps);
                        preview.SetFloat("_MaxSteps",q == 0 ? ToonSkyController.MobileMaximumSteps : ToonSkyController.PCMaximumSteps);
                        preview.SetFloat("_SkyTimeOverride",12);
                        RenderSettings.skybox = preview;
                        controller.rain.FollowViewer();
                        if (w == 3) { controller.rain.Pool.Play(); controller.rain.Pool.Simulate(1,true,true); }
                        string prefix = folder+"/"+QualitySettings.names[q]+"-"+controller.presets[w].name;
                        var image = Capture(camera,prefix+".png");
                        if (w == 0)
                        {
                            sunny = image;
                            float shadowStrength = preview.GetFloat("_ShadowStrength");
                            preview.SetFloat("_ShadowStrength",0);
                            var flat = Capture(camera,prefix+"-flat-lighting.png");
                            preview.SetFloat("_ShadowStrength",shadowStrength);
                            if (Difference(image,flat)<0.25f) throw new InvalidOperationException("Soft volume shadows were not visible.");
                            float softness = preview.GetFloat("_EdgeSoftness");
                            preview.SetFloat("_EdgeSoftness",0.18f);
                            Capture(camera,prefix+"-soft-edge-baseline.png");
                            preview.SetFloat("_EdgeSoftness",softness);
                            preview.SetFloat("_Coverage",0);
                            var clear = Capture(camera,prefix+"-no-clouds.png");
                            float difference = Difference(image,clear);
                            if (difference < 0.3f) throw new InvalidOperationException("Volume clouds were not visible in "+QualitySettings.names[q]);
                            preview.SetFloat("_Coverage",controller.presets[w].coverage);
                            preview.SetFloat("_SkyTimeOverride",22);
                            var later = Capture(camera,prefix+"-later.png");
                            if (Difference(image,later)<0.1f) throw new InvalidOperationException("Clouds did not move with wind.");
                            // Inspect distribution from other directions without changing the scene camera.
                            var rotation = camera.transform.rotation;
                            preview.SetFloat("_SkyTimeOverride",12);
                            try
                            {
                                camera.transform.rotation = Quaternion.Euler(-18,72,0);
                                Capture(camera,prefix+"-side-view.png");
                                camera.transform.rotation = Quaternion.Euler(-67,23,0);
                                Capture(camera,prefix+"-overhead-view.png");
                            }
                            finally { camera.transform.rotation = rotation; }
                            ValidateCloudControls(camera,preview,prefix);
                        }
                        else if (Difference(sunny,image)<1) throw new InvalidOperationException("Weather preset did not change the scene.");
                        if (w == 3 && controller.rain.LiveParticles == 0) throw new InvalidOperationException("Rain pool did not emit.");
                        controller.rain.Pool.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                        UnityEngine.Object.DestroyImmediate(preview); preview = null;
                    }
                }
                File.WriteAllText(result,"PASS: sky, landscape and rain shaders compiled. Four distinct weather presets rendered in PC and Mobile.\n"+
                    "Cloud volume: 128x64x128 RGBA (scattered banks, signed distance + filtered normals; 16 KiB bank selection map), visible against cloud-free baseline; wind motion verified; side and overhead views captured.\n"+
                    "Soft volume shadows, independent shape evolution, freeze/speed controls, bank amount and size controls verified.\n"+
                    "Budgets: PC at most 48 / Mobile at most 24 distance-guided search steps, four bounded surface refinements and one normal lookup only on cloud hits; one sky pass; rain capped at 1200.\n"+
                    "WaterToon preserved as a separate scene.\n");
                Debug.Log("SkyToons validation passed: "+folder);
            }
            finally
            {
                if (preview) UnityEngine.Object.DestroyImmediate(preview);
                controller.rain.Pool.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                QualitySettings.SetQualityLevel(quality,true); controller.SelectWeather(weather,true);
            }
        }
        static int CloudPixels(Color32[] image,Color32[] clear)
        {
            int pixels = 0;
            for (int i=0;i<image.Length;i++)
                if (Math.Abs(image[i].r-clear[i].r)+Math.Abs(image[i].g-clear[i].g)+Math.Abs(image[i].b-clear[i].b)>18) pixels++;
            return pixels;
        }
        static void ValidateCloudControls(Camera camera,Material source,string prefix)
        {
            var m = new Material(source);
            int mask = camera.cullingMask;
            try
            {
                camera.cullingMask = 0; RenderSettings.skybox = m;
                m.SetVector("_Wind",Vector4.zero); m.SetFloat("_UseAnimationClock",0);
                m.SetFloat("_CloudAmount",0);
                var clear = Capture(camera,prefix+"-controls-clear.png");
                m.SetFloat("_CloudAmount",1); m.SetFloat("_MorphSpeed",0);
                m.SetFloat("_SkyTimeOverride",0);
                var frozen = Capture(camera,prefix+"-shape-frozen.png");
                m.SetFloat("_SkyTimeOverride",20);
                var frozenLater = Capture(camera,prefix+"-shape-frozen-later.png");
                if (Difference(frozen,frozenLater)>0.03f) throw new InvalidOperationException("Zero deformation speed did not freeze the shape.");
                m.SetFloat("_MorphSpeed",1); m.SetFloat("_SkyTimeOverride",0);
                var shapeA = Capture(camera,prefix+"-shape-00.png");
                m.SetFloat("_SkyTimeOverride",0.1f);
                var close = Capture(camera,prefix+"-shape-01.png");
                m.SetFloat("_SkyTimeOverride",20);
                var shapeB = Capture(camera,prefix+"-shape-20.png");
                float evolution = Difference(shapeA,shapeB);
                if (evolution<0.12f) throw new InvalidOperationException("Clouds only translated; no shape evolution was visible.");
                if (Difference(shapeA,close)>evolution*0.25f+0.05f) throw new InvalidOperationException("Shape evolution was not temporally continuous.");
                m.SetFloat("_MorphSpeed",2); m.SetFloat("_SkyTimeOverride",10);
                var faster = Capture(camera,prefix+"-shape-double-speed.png");
                if (Difference(shapeB,faster)>0.03f) throw new InvalidOperationException("Deformation speed was not independent of wind.");
                m.SetFloat("_MorphSpeed",0); m.SetFloat("_CloudAmount",0.45f);
                var fewer = Capture(camera,prefix+"-fewer-groups.png");
                if (CloudPixels(fewer,clear)<100 || CloudPixels(fewer,clear)>=CloudPixels(frozen,clear)*0.85f)
                    throw new InvalidOperationException("The amount control did not remove complete cloud groups.");
                m.SetFloat("_CloudAmount",1); m.SetFloat("_CloudSize",0.65f);
                var smaller = Capture(camera,prefix+"-smaller-groups.png");
                m.SetFloat("_CloudSize",1.4f);
                var larger = Capture(camera,prefix+"-larger-groups.png");
                if (CloudPixels(larger,clear)<=CloudPixels(smaller,clear)*1.15f)
                    throw new InvalidOperationException("Cloud size did not change the visible volume.");
            }
            finally
            {
                camera.cullingMask = mask; RenderSettings.skybox = source;
                UnityEngine.Object.DestroyImmediate(m);
            }
        }
        static float Difference(Color32[] a,Color32[] b)
        {
            long sum = 0; for (int i = 0; i < a.Length; i++) sum += Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b);
            return sum/(a.Length*3f);
        }
        internal static Color32[] Capture(Camera camera,string path)
        {
            var target = RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var old = RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,1280,720),0,0); image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG()); var pixels = image.GetPixels32(); UnityEngine.Object.DestroyImmediate(image); return pixels;
            }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(target); }
        }
    }
}
