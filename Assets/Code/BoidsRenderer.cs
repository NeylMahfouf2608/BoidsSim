using UnityEngine;
using UnityEngine.VFX;
public class BoidsRenderer : MonoBehaviour
{
    public ComputeShader computeShader;
    public Material boidMaterial;
    public Mesh boidMesh;

    public int boidsCount = 20000;

    private GraphicsBuffer boidsBuffer;
    private ComputeBuffer obstaclesBuffer;
    private ComputeBuffer argsBuffer;
    private ComputeBuffer waypointsBuffer;

    private ComputeBuffer gridOffsetsBuffer;
    private ComputeBuffer boidNextBuffer;

    private int numCells = 100000;

    [Range(1f, 50f)] public float audioSensitivity = 10f;
    public float audioSmoothSpeed = 15f;

    private float[] audioSpectrum = new float[512];
    private float smoothedBass = 0f;

    public Texture2D terrainHeightmap;
    public Vector3 terrainCenter = Vector3.zero;
    public Vector3 terrainSize = new Vector3(500f, 100f, 500f);
    [Range(100, 500f)] public float minAltitude = 100f;
    [Range(100, 1000f)] public float maxAltitude = 500;
    [Range(0f, 200f)] public float terrainForce = 50f;
    Vector3 spawnCenter = new Vector3(500, 150f, 500f);
    float spawnRadius = 50f;

    public Transform[] circuitWaypoints;

    private int clearGridKernel;
    private int populateGridKernel;
    private int mainKernel;

    public int speciesCount = 3;
    [Range(1f, 200f)] public float maxSpeed = 5f;

    [Range(0.1f, 15f)] public float perceptionRadius = 5f;
    [Range(0.1f, 10f)] public float separationRadius = 2f;
    [Range(0f, 10f)] public float separationWeight = 2.5f;
    [Range(0f, 10f)] public float alignmentWeight = 1f;
    [Range(0f, 10f)] public float cohesionWeight = 1f;

    [Range(0.1f, 10f)] public float avoidanceRadius = 3f; //obsolete
    [Range(0f, 50f)] public float avoidanceForce = 10f;

    [Range(0f, 5f)] public float targetWeight = 1f;
    public Transform targetTerrain;

    [Range(5f, 50f)] public float repulsionRadius = 20f;
    [Range(10f, 1000f)] public float repulsionForce = 300f;
    [Range(20f, 300f)] public float tornadoRadius = 100f;
    [Range(10f, 1500f)] public float tornadoForce = 400f;

    [Range(0f, 20f)] public float turbulenceStrength = 5f;
    [Range(0.01f, 1f)] public float turbulenceScale = 0.2f;
    public VisualEffect vfxGraph;

    void Start()
    {
        clearGridKernel = computeShader.FindKernel("ClearGrid");
        populateGridKernel = computeShader.FindKernel("PopulateGrid");
        mainKernel = computeShader.FindKernel("CSMain");

        boidsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, boidsCount, System.Runtime.InteropServices.Marshal.SizeOf(typeof(BoidData)));
        BoidData[] boids = new BoidData[boidsCount];

        for (int i = 0; i < boidsCount; i++)
        {
            boids[i] = new BoidData
            {
                position = spawnCenter + UnityEngine.Random.insideUnitSphere * spawnRadius,
                velocity = UnityEngine.Random.insideUnitSphere * maxSpeed,
                species = UnityEngine.Random.Range(0, speciesCount)
            };
        }
        boidsBuffer.SetData(boids);

        gridOffsetsBuffer = new ComputeBuffer(numCells, sizeof(int));
        boidNextBuffer = new ComputeBuffer(boidsCount, sizeof(int));

        waypointsBuffer = new ComputeBuffer(circuitWaypoints.Length, sizeof(float) * 3); //obsolete
        Vector3[] wpPositions = new Vector3[circuitWaypoints.Length];
        for (int i = 0; i < circuitWaypoints.Length; i++)
            wpPositions[i] = circuitWaypoints[i].position;
        waypointsBuffer.SetData(wpPositions);

        obstaclesBuffer = new ComputeBuffer(1, 28); //obsolete
        ObstacleData[] obstacles = new ObstacleData[1];
        obstacles[0] = new ObstacleData { position = Vector3.zero, size = new Vector3(5, 5, 5), type = 0 };
        obstaclesBuffer.SetData(obstacles);

        argsBuffer = new ComputeBuffer(1, 5 * sizeof(uint), ComputeBufferType.IndirectArguments);
        uint[] args = new uint[5];
        args[0] = (uint)boidMesh.GetIndexCount(0);
        args[1] = (uint)boidsCount;
        args[2] = (uint)boidMesh.GetIndexStart(0);
        args[3] = (uint)boidMesh.GetBaseVertex(0);
        args[4] = 0;
        argsBuffer.SetData(args);

        boidMaterial.SetBuffer("_BoidsBuffer", boidsBuffer);
    }

    void Update()
    {

        AudioListener.GetSpectrumData(audioSpectrum, 0, FFTWindow.Blackman);

        float currentBass = 0f;
        for (int i = 0; i < 5; i++)
        {
            currentBass += audioSpectrum[i];
        }

        smoothedBass = Mathf.Lerp(smoothedBass, currentBass * audioSensitivity, Time.deltaTime * audioSmoothSpeed);

        computeShader.SetFloat("_AudioPulse", smoothedBass);
        boidMaterial.SetFloat("_AudioPulse", smoothedBass);

        if (terrainHeightmap != null)
        {
            computeShader.SetTexture(mainKernel, "_Heightmap", terrainHeightmap);
        }
        computeShader.SetVector("_TerrainPosition", targetTerrain.transform.position);
        computeShader.SetVector("_TerrainSize", terrainSize);
        computeShader.SetFloat("_MinAltitude", minAltitude);
        computeShader.SetFloat("_MaxAltitude", maxAltitude);
        computeShader.SetFloat("_TerrainForce", terrainForce);
        computeShader.SetInt("_BoidsCount", boidsCount);
        computeShader.SetInt("_ObstaclesCount", 0);
        computeShader.SetFloat("_DeltaTime", Time.deltaTime);
        computeShader.SetFloat("_MaxSpeed", maxSpeed);
        computeShader.SetFloat("_AvoidanceRadius", avoidanceRadius);
        computeShader.SetFloat("_AvoidanceForce", avoidanceForce);
        computeShader.SetFloat("_PerceptionRadius", perceptionRadius);
        computeShader.SetFloat("_SeparationRadius", separationRadius);
        computeShader.SetFloat("_SeparationWeight", separationWeight);
        computeShader.SetFloat("_AlignmentWeight", alignmentWeight);
        computeShader.SetFloat("_CohesionWeight", cohesionWeight);
        computeShader.SetInt("_NumCells", numCells);
        computeShader.SetFloat("_Time", Time.time);
        computeShader.SetFloat("_TurbulenceStrength", turbulenceStrength);
        computeShader.SetFloat("_TurbulenceScale", turbulenceScale);
        computeShader.SetFloat("_TargetWeight", targetWeight);

        computeShader.SetBuffer(clearGridKernel, "_GridOffsetsBuffer", gridOffsetsBuffer);
        int clearGroups = Mathf.CeilToInt(numCells / 64f);
        computeShader.Dispatch(clearGridKernel, clearGroups, 1, 1);

        computeShader.SetBuffer(populateGridKernel, "_BoidsBuffer", boidsBuffer);
        computeShader.SetBuffer(populateGridKernel, "_GridOffsetsBuffer", gridOffsetsBuffer);
        computeShader.SetBuffer(populateGridKernel, "_BoidNextBuffer", boidNextBuffer);
        int boidGroups = Mathf.CeilToInt(boidsCount / 64f);
        computeShader.Dispatch(populateGridKernel, boidGroups, 1, 1);

        computeShader.SetBuffer(mainKernel, "_BoidsBuffer", boidsBuffer);
        computeShader.SetBuffer(mainKernel, "_GridOffsetsBuffer", gridOffsetsBuffer);
        computeShader.SetBuffer(mainKernel, "_BoidNextBuffer", boidNextBuffer);
        if (obstaclesBuffer != null) computeShader.SetBuffer(mainKernel, "_ObstaclesBuffer", obstaclesBuffer);

        computeShader.Dispatch(mainKernel, boidGroups, 1, 1);

        if (vfxGraph != null && boidsBuffer != null)
        {
            vfxGraph.SetGraphicsBuffer("BoidsBuffer", boidsBuffer);
            vfxGraph.SetInt("BoidsCount", boidsCount);
        }

        Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        Graphics.DrawMeshInstancedIndirect(boidMesh, 0, boidMaterial, bounds, argsBuffer);
        computeShader.SetFloat("_TornadoRadius", tornadoRadius);
        computeShader.SetFloat("_TornadoForce", tornadoForce);

        bool isLeftClick = Input.GetMouseButton(0);
        bool isRightClick = Input.GetMouseButton(1);
        bool isTornado = Input.GetKey(KeyCode.T);

        if (isLeftClick || isRightClick || isTornado)
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);

            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                Vector3 mouseWorldPosition = hit.point;
                computeShader.SetVector("_MousePosition", mouseWorldPosition);

                computeShader.SetInt("_IsRepulsionActive", isRightClick ? 1 : 0);
                computeShader.SetInt("_IsMouseActive", isLeftClick ? 1 : 0);
                computeShader.SetInt("_IsTornadoActive", isTornado ? 1 : 0);
            }
            else
            {
                Plane mathPlane = new Plane(Vector3.up, Vector3.zero);
                if (mathPlane.Raycast(ray, out float enter))
                {
                    Vector3 mouseWorldPosition = ray.GetPoint(enter);
                    computeShader.SetVector("_MousePosition", mouseWorldPosition);

                    computeShader.SetInt("_IsRepulsionActive", isRightClick ? 1 : 0);
                    computeShader.SetInt("_IsMouseActive", isLeftClick ? 1 : 0);
                    computeShader.SetInt("_IsTornadoActive", isTornado ? 1 : 0);
                }
            }
        }
        else
        {
            computeShader.SetInt("_IsMouseActive", 0);
            computeShader.SetInt("_IsRepulsionActive", 0);
            computeShader.SetInt("_IsTornadoActive", 0);
        }
    }

    void OnDestroy()
    {
        if (boidsBuffer != null) boidsBuffer.Release();
        if (obstaclesBuffer != null) obstaclesBuffer.Release();
        if (argsBuffer != null) argsBuffer.Release();
        if (waypointsBuffer != null) waypointsBuffer.Release();
        if (gridOffsetsBuffer != null) gridOffsetsBuffer.Release();
        if (boidNextBuffer != null) boidNextBuffer.Release();
    }
}