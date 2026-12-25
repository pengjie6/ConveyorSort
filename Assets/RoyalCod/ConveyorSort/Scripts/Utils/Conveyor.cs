// Builds the conveyor mesh, spline path, and runtime geometry from level data.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Splines;

namespace ConveyorSort
{
    public class Conveyor : MonoBehaviour
    {
        private MeshFilter _bodyMeshFilter;
        private MeshRenderer _bodyRenderer;
        private MeshFilter _beltMeshFilter;
        private MeshRenderer _beltRenderer;

        private Transform _bodyTr;
        private Transform _beltTr;
        
        private Vector3[] _points;
        private int _segmentsPerCurve;
        private float _beltWidth;
        private float _beltYOffset;
        private float _width;
        private float _height;
        
        public Spline ConveyorPath { get; private set; }

        public MeshRenderer BeltRenderer => _beltRenderer;

        public void Initialize(LevelConfig levelConfig)
        {
            var conveyorConfig = levelConfig.ConveyorConfig;
            var bodyObj = new GameObject("Body");
            var beltObj = new GameObject("Belt");
            
            _bodyTr = bodyObj.transform;
            _beltTr = beltObj.transform;
            
            _bodyTr.SetParent(transform);
            _beltTr.SetParent(transform);
            
            _bodyMeshFilter = bodyObj.AddComponent<MeshFilter>();
            _bodyRenderer = bodyObj.AddComponent<MeshRenderer>();
            
            _beltMeshFilter = beltObj.AddComponent<MeshFilter>();
            _beltRenderer = beltObj.AddComponent<MeshRenderer>();
            
            _bodyRenderer.sharedMaterial = conveyorConfig.BodyMaterial;
            _beltRenderer.material = conveyorConfig.BeltMaterial;
            
            _segmentsPerCurve = conveyorConfig.SegmentsPerCurve;
            _beltWidth = conveyorConfig.BeltWidth;
            _beltYOffset = conveyorConfig.BeltYOffset;
            _width = conveyorConfig.Width;
            _height = conveyorConfig.Height;
            
            _points = BuildLocalControlPoints(levelConfig);
            
            Generate();
        }
        
        private Vector3[] BuildLocalControlPoints(LevelConfig levelConfig)
        {
            return levelConfig.ConveyorMapPoints
                .Select(point =>
                {
                    Vector3 worldPoint = new Vector3(point.x, 0, point.y);
                    return transform.InverseTransformPoint(worldPoint);
                })
                .ToArray();
        }

        [ContextMenu("Generate Conveyor")]
        public void Generate()
        {
            if (_points == null || _points.Length < 2)
                return;

            List<Vector3> path = BuildPath();
            ConveyorPath = new Spline
            {
                Knots = path.Select(x => new BezierKnot(x))
            };

            _bodyMeshFilter.sharedMesh = BuildBodyMesh(path);
            _beltMeshFilter.sharedMesh = BuildBeltMesh(path);
        }

        private List<Vector3> BuildPath()
        {
            var path = new List<Vector3>();

            for (int i = 0; i < _points.Length - 1; i++)
            {
                Vector3 p0 = GetPoint(i - 1);
                Vector3 p1 = GetPoint(i);
                Vector3 p2 = GetPoint(i + 1);
                Vector3 p3 = GetPoint(i + 2);

                for (int s = 0; s < _segmentsPerCurve; s++)
                {
                    float t = s / (float)_segmentsPerCurve;
                    path.Add(CatmullRomToBezier(p0, p1, p2, p3, t));
                }
            }

            path.Add(_points[^1]);
            return path;
        }

        private Vector3 GetPoint(int index)
        {
            return _points[Mathf.Clamp(index, 0, _points.Length - 1)];
        }

        private Vector3 CatmullRomToBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            Vector3 b0 = p1;
            Vector3 b1 = p1 + (p2 - p0) / 6f;
            Vector3 b2 = p2 - (p3 - p1) / 6f;
            Vector3 b3 = p2;

            float u = 1f - t;

            return
                u * u * u * b0 +
                3f * u * u * t * b1 +
                3f * u * t * t * b2 +
                t * t * t * b3;
        }

        private Mesh BuildBodyMesh(List<Vector3> path)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uvs = new List<Vector2>();

            AddSurface(path, vertices, triangles, uvs, Surface.Top);
            AddSurface(path, vertices, triangles, uvs, Surface.Right);
            AddSurface(path, vertices, triangles, uvs, Surface.Bottom);
            AddSurface(path, vertices, triangles, uvs, Surface.Left);

            var mesh = new Mesh
            {
                name = "Generated Conveyor Body"
            };

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }

        private Mesh BuildBeltMesh(List<Vector3> path)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uvs = new List<Vector2>();

            float halfWidth = _beltWidth * 0.5f;
            float y = _height * 0.5f + _beltYOffset;
            float distance = 0f;

            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0)
                    distance += Vector3.Distance(path[i - 1], path[i]);

                Vector3 forward = GetForward(path, i);
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 center = path[i] + Vector3.up * y;

                vertices.Add(center - right * halfWidth);
                vertices.Add(center + right * halfWidth);

                uvs.Add(new Vector2(0f, distance));
                uvs.Add(new Vector2(1f, distance));
            }

            AddStripTriangles(path.Count, 2, triangles);

            var mesh = new Mesh
            {
                name = "Generated Conveyor Belt"
            };

            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            return mesh;
        }

        private enum Surface
        {
            Top,
            Right,
            Bottom,
            Left
        }

        private void AddSurface(
            List<Vector3> path,
            List<Vector3> vertices,
            List<int> triangles,
            List<Vector2> uvs,
            Surface surface)
        {
            int startIndex = vertices.Count;

            float halfWidth = _width * 0.5f;
            float halfHeight = _height * 0.5f;
            float distance = 0f;

            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0)
                    distance += Vector3.Distance(path[i - 1], path[i]);

                Vector3 forward = GetForward(path, i);
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

                Vector3 leftTop = path[i] - right * halfWidth + Vector3.up * halfHeight;
                Vector3 rightTop = path[i] + right * halfWidth + Vector3.up * halfHeight;
                Vector3 rightBottom = path[i] + right * halfWidth - Vector3.up * halfHeight;
                Vector3 leftBottom = path[i] - right * halfWidth - Vector3.up * halfHeight;

                switch (surface)
                {
                    case Surface.Top:
                        vertices.Add(leftTop);
                        vertices.Add(rightTop);
                        break;

                    case Surface.Right:
                        vertices.Add(rightTop);
                        vertices.Add(rightBottom);
                        break;

                    case Surface.Bottom:
                        vertices.Add(rightBottom);
                        vertices.Add(leftBottom);
                        break;

                    case Surface.Left:
                        vertices.Add(leftBottom);
                        vertices.Add(leftTop);
                        break;
                }

                uvs.Add(new Vector2(0f, distance));
                uvs.Add(new Vector2(1f, distance));
            }

            AddStripTriangles(path.Count, 2, triangles, startIndex);
        }

        private void AddStripTriangles(int ringCount, int verticesPerRing, List<int> triangles, int startIndex = 0)
        {
            for (int i = 0; i < ringCount - 1; i++)
            {
                int current = startIndex + i * verticesPerRing;
                int next = startIndex + (i + 1) * verticesPerRing;

                triangles.Add(current);
                triangles.Add(next);
                triangles.Add(current + 1);

                triangles.Add(current + 1);
                triangles.Add(next);
                triangles.Add(next + 1);
            }
        }

        private Vector3 GetForward(List<Vector3> path, int index)
        {
            if (index == 0)
                return (path[1] - path[0]).normalized;

            if (index == path.Count - 1)
                return (path[^1] - path[^2]).normalized;

            return (path[index + 1] - path[index - 1]).normalized;
        }
    }
}
