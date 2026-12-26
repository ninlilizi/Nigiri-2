using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NKLI.Nigiri.VoxelSystem {

	public class GPUVoxelData : IDisposable {

		public ComputeBuffer Buffer { get { return buffer; } }

		public int Width { get { return width; } }
		public int Height { get { return height; } }
		public int Depth { get { return depth; } }
		public float UnitLength { get { return unitLength; } }

		int width, height, depth;
		float unitLength;

		ComputeBuffer buffer;
        Voxel_g[] voxels;

		// Reference to trigger callback after async readback
		private Nigiri_MeshEncoder CallbackObject;

		public GPUVoxelData(ComputeBuffer buf, int w, int h, int d, float u) {
			buffer = buf;
			width = w;
			height = h;
			depth = d;
			unitLength = u;
		}


		public Voxel_g[] GetData(Nigiri_MeshEncoder _callbackObject) {
            // cache
            if(voxels is null) {
                voxels = new Voxel_g[Buffer.count];
				//Buffer.GetData(voxels);

				CallbackObject = _callbackObject;

				// Queue up async readback of feedback data
				AsyncGPUReadback.Request(Buffer, OnCompletedListReadback);
			}
			return voxels;
		}


		void OnCompletedListReadback(AsyncGPUReadbackRequest request)
		{
			if (request.hasError)
			{
				Debug.Log("GPU readback error detected.");
				return;
			}
			
			// Copy feedback data into local array
			Voxel_g[] feedbackVoxeldata = new Voxel_g[request.GetData<Voxel_g>().Length];
			request.GetData<Voxel_g>().CopyTo(feedbackVoxeldata);

            // Pass data back to mesh encoder and trigger next phase
			CallbackObject.ProcessInsertionFeedbackDataRealtimeCallback(feedbackVoxeldata);

			// Release the memory used by the feedback buffers
			feedbackVoxeldata = null;
			Buffer.Release();
		}


		#region IDisposable + Unity Scriped Destruction support
        private bool disposedValue = false;

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
					// Final cleanup code goes here
					buffer.Release();
				}

                disposedValue = true;
            }
        }

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool disposing) above.
            Dispose(true);
        }

        public void OnDestroy()
        {
            Dispose();
        }

        ~GPUVoxelData()
        {
            Dispose();
        }
        #endregion
	}
}

