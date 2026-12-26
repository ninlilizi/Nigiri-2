<h3>This project has been deprecated in favour of Nigiri-NG, a fully DXR based ray-tracing engine</h3>

I present this project as a curosity, as don't consider it worthy of production.

<h3>Be aware the documentation for this project is stored in the Wiki of the Nigiri-1 repo found here https://github.com/ninlilizi/Nigiri-1/wiki</h3>

<p align="center" style="display: inline-block;">
  <img height="256px" width="597px" src="https://i.imgur.com/qZMa7px.jpg">
</p>

### A dynamic, sparse voxel octree based global illumination system for Unity.

# Features.
* 2D & Single Pass Stereo Rendering
* Runs on Unity version 2018.4 ONLY (Will update, time permitting.)
* Depth buffer based voxelisation is less GPU intensive than other methods.
* Supports adding GI to 3rd party plugins that otherwise don't expose geometary to Unity.
* Multi-threaded to minimise use of the main thread.
* Asynchronous GPU reads throughout.
* Sparse octree based data storage and tracing.
* Sparse octree voxelizer is desiged as a [plugable module](https://github.com/ninlilizi/Nigiri-1/wiki/Module:-SVO-Voxelizer) to allow pain free custom integrations

# Compatibility
* The standard render pipeline is supported, only.
* Compatible with Windows and DirectX, only.  

Full policy on update and compatibility support is supplied on [the Wiki](https://github.com/ninlilizi/Nigiri-1/wiki)


## Development updates
[**Roadmap**](https://github.com/ninlilizi/Nigiri-1/wiki/Roadmap)  


## Getting started
[How to download and correctly setup both your project and scene.](https://github.com/ninlilizi/Nigiri-1/wiki/Getting-started)  


## Community
If you need some help, feel free to ask any questions in the [Discord](https://discord.gg/QQspUgm).   
A Unity Forum thread will also be available at a later time.

## Licence
All code contributions and inclusions are to the best of my knowledge, MIT.

* Special mention to the following, for testing and introducing me to a world of new ideas and techniques:</br>
Sonikku A, neoshaman, [ddutchie](https://github.com/ddutchie), jefferytitan, shinyclef

[Major contributions for specific components detailed here](https://github.com/ninlilizi/Nigiri/blob/master/LICENSE)</br>


# Attributions
* [Sonic Ether for SEGI](https://github.com/sonicether/SEGI)<br>
* [Cat Like Coding for FXAA](https://catlikecoding.com/unity/tutorials/advanced-rendering/fxaa/)<br>
* [Cat Like Coding for Bulk of Spherical Harmics shader](https://catlikecoding.com/unity/tutorials/rendering/part-20/)<br>
* [keijiro for Gaussian Blur](https://github.com/keijiro)<br>
* [keijiro for Tonemapping](https://github.com/keijiro/ColorSuite)
* [For depth based voxelization](https://github.com/parikshit6321/PVGI/blob/master/Assets/ProgressiveVoxelizedGI/Shaders/VoxelGridEntry.compute)
* [Forceflow for Morten (de)coding](https://github.com/Forceflow/libmorton)
