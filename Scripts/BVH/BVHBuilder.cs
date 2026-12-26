using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NKLI.Nigiri.SVO;
using UnityEngine;

namespace NKLI.Nigiri
{
    [ExecuteAlways]
    public class BVHBuilder : MonoBehaviour
    {
        private static BVHBuilder _instance;


        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public struct MeshBound
        {
            public string name;
            public Bounds bounds;

            public MeshBound(Nigiri_MeshEncoder _meshEncoder, Bounds _bounds)
            {
                name = _meshEncoder.name;
                bounds = _bounds;
            }
        }


        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public class BVHTree
        {
            public Bounds bounds;
            public List<BVHLeaf> leaves;
            public BVHTree[] branches;
        }

        [Serializable]
        [StructLayout(LayoutKind.Sequential)]
        public struct BVHLeaf
        {
            public string name;
            public Bounds bounds;

            public BVHLeaf(string _name, Bounds _bounds)
            {
                name = _name;
                bounds = _bounds;
            }
        }


        [NonSerialized] private readonly Dictionary<Nigiri_MeshEncoder, MeshBound> boundsDict = new Dictionary<Nigiri_MeshEncoder, MeshBound>();
        [SerializeField] public MeshBound[] boundsArray;

        [SerializeField] public BVHTree Tree;

        [SerializeField] public Vector2Int[] BVHLinearBranches;
        [SerializeField] public Vector2[] BVHLinearLeaves;


        private void OnEnable()
        {
            _instance = this;
        }

        private void OnDisable()
        {
            boundsDict?.Clear();
            boundsArray = null;
        }

        public static BVHBuilder Instance()
        {
            return _instance;
        }

        public static bool Exists()
        {
            return (!(_instance is null));
        }


        /// <summary>
        /// Builds BVH from list of object AABSs
        /// </summary>
        private void BuildTree()
        {
            try
            {
                BVHLinearBranches = new Vector2Int[1];
                BVHLinearLeaves = new Vector2[1];

                // Calculate initial boundaries
                Bounds outerBounds = new Bounds();

                float areaSize = OctreeManager.Instance().OctreeAreaSize;
                float halfAreaSize = areaSize / 2;

                outerBounds.SetMinMax(new Vector3(-halfAreaSize, -halfAreaSize, -halfAreaSize),
                    new Vector3(halfAreaSize, halfAreaSize, halfAreaSize));

                // Initialises fresh tree
                Tree = new BVHTree();
                Tree.bounds.SetMinMax(outerBounds.min, outerBounds.max);
                Tree.leaves = new List<BVHLeaf>();

                // Initial copy of AABBs into root leaves
                foreach (KeyValuePair<Nigiri_MeshEncoder, MeshBound> row in boundsDict)
                {
                    BVHLeaf leaf = new BVHLeaf(row.Value.name, row.Value.bounds);
                    Tree.leaves.Add(leaf);
                }

                // Store for later
                int leafCount = Tree.leaves.Count;

                // Recursive filtering of leaves to branches
                SplitBranch(Tree);

                // Initialise target arrays
                BVHLinearBranches = new Vector2Int[1024];
                BVHLinearLeaves = new Vector2[leafCount];

                // Copy to linear arrays
                CopyToLinear(Tree);

                // Writes output
                //DebugOutput();
            }
            catch (Exception ex)
            {
                Debug.LogError("Error building linear BVH" + Environment.NewLine + ex);
            }
        }


        /// <summary>
        /// Called recursively to filter bounds into children
        /// </summary>
        /// <param name="target"></param>
        /// <param name="depth"></param>
        private void SplitBranch(BVHTree target, int depth = 0)
        {
            // Initialise branches
            target.branches = new BVHTree[2];
            target.branches[0] = new BVHTree();
            target.branches[1] = new BVHTree();

            // Calculate new bounds
            float xMin0 = target.bounds.min.x;
            float xMax0 = target.bounds.center.x;

            float xMin1 = target.bounds.center.x;
            float xMax1 = target.bounds.max.x;

            float xDivider = target.bounds.center.x;

            Vector3 boundsMin0 = new Vector3(xMin0, target.bounds.min.y, target.bounds.min.z);
            Vector3 boundsMax0 = new Vector3(xMax0, target.bounds.min.y, target.bounds.min.z);

            Vector3 boundsMin1 = new Vector3(xMin1, target.bounds.min.y, target.bounds.min.z);
            Vector3 boundsMax1 = new Vector3(xMax1, target.bounds.min.y, target.bounds.min.z);

            target.branches[0].bounds.SetMinMax(boundsMin0, boundsMax0);
            target.branches[1].bounds.SetMinMax(boundsMin1, boundsMax1);

            // Initialise target leaves
            List<BVHLeaf> parentLeaves = new List<BVHLeaf>();
            List<BVHLeaf> child0Leaves = new List<BVHLeaf>();
            List<BVHLeaf> child1Leaves = new List<BVHLeaf>();

            // Filter leaves into branches
            foreach (BVHLeaf row in target.leaves)
            {
                if (row.bounds.min.x < xDivider && row.bounds.max.x < xDivider) child0Leaves.Add(row);
                else if (row.bounds.min.x > xDivider && row.bounds.max.x > xDivider) child1Leaves.Add(row);
                else parentLeaves.Add(row);
            }

            // Assigns to tree
            target.leaves = parentLeaves;
            target.branches[0].leaves = child0Leaves;
            target.branches[1].leaves = child1Leaves;

            // Recurse
            if (depth < 8) // For a depth of 10
            {
                ++depth;
                SplitBranch(target.branches[0], depth); // Recurse
                SplitBranch(target.branches[1], depth); // Recurse
            }
        }

        private int CopyToLinear(BVHTree target, int depth = 0, int depthRowStart = 0, int depthRowIndex = 0, int leafWritePosition = 0)
        {
            // Calculate indices
            int leafWritePositionStart = leafWritePosition;
            int leafWritePositionLength = target.leaves.Count;

            // Copy leaf bounds
            for(int i = 0; i < target.leaves.Count; ++i)
            {
                // Calculate bound min/max position
                float min = Mathf.Min(target.leaves[i].bounds.min.x, Math.Min(target.leaves[i].bounds.min.y, target.leaves[i].bounds.min.z));
                float max = Mathf.Max(target.leaves[i].bounds.max.x, Math.Max(target.leaves[i].bounds.max.y, target.leaves[i].bounds.max.z));

                BVHLinearLeaves[leafWritePosition] = new Vector2(min, max);
                ++leafWritePosition;
            }

            // copy indices to linear branch
            BVHLinearBranches[depthRowStart + depthRowIndex] = new Vector2Int(leafWritePositionStart, leafWritePositionLength);

            // Recurse
            if (depth < 8) // For a depth of 10
            {
                ++depth;
                depthRowIndex *= 2;
                depthRowStart += (int)Math.Pow(2, depth);
                leafWritePosition = CopyToLinear(target.branches[0], depth, depthRowStart, depthRowIndex, leafWritePosition); // Recurse
                leafWritePosition = CopyToLinear(target.branches[1], depth, depthRowStart, depthRowIndex + 1, leafWritePosition); // Recurse
            }

            return leafWritePosition;
        }


        public void DebugOutput()
        {
            string branches = "";
            for (int i = 0; i < BVHLinearBranches.Length; ++i)
            {
                branches += BVHLinearBranches[i].ToString();
            }

            string leaves = "";
            for (int i = 0; i < BVHLinearLeaves.Length; ++i)
            {
                leaves += BVHLinearLeaves[i].ToString();
            }

            Debug.Log("linear branches: '" + branches + "'");
            Debug.Log("linear leaves: '" + leaves + "'");
        }


        /// <summary>
        /// Dummy function to receive bounds from encoders and regenerate the tree
        /// </summary>
        /// <param name="encoder"></param>
        /// <param name="bound"></param>
        public void AddBounds(Nigiri_MeshEncoder encoder, Bounds bound)
        {
            MeshBound meshBound = new MeshBound(encoder, bound);

            if (boundsDict.ContainsKey(encoder)) boundsDict.Remove(encoder);
            boundsDict.Add(encoder, meshBound);

            boundsArray = new MeshBound[boundsDict.Count];
            boundsDict.Values.CopyTo(boundsArray, 0); // Just for inspector visibility

            // Builds the tree from the bounds dictionary
            BuildTree();
        }
    }
}