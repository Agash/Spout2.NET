// What the library and its tests call, by header, library and name. Everything else in the headers stays out.
sealed record Bindings
{
    public static readonly Bindings Library = new()
    {
        Name = "library",
        Namespace = "Spout2.NET.Native",
        Output = ["src", "Spout2.NET", "Native", "Generated"],
        Headers = ["windows.h", "d3d11_4.h", "d3d12.h", "dxgi1_2.h", "GL/gl.h"],
        Traverse =
        [
            "um/GL/gl.h",
            "um/d3d11.h",
            "um/d3d11_1.h",
            "um/d3d11_3.h",
            "um/d3d11_4.h",
            "um/d3d12.h",
            "um/d3dcommon.h",
            "um/handleapi.h",
            "um/memoryapi.h",
            "um/synchapi.h",
            "um/winbase.h",
            "um/wingdi.h",
            "um/winnt.h",
            "shared/dxgi.h",
            "shared/dxgi1_2.h",
            "shared/dxgicommon.h",
            "shared/dxgiformat.h",
            "shared/winerror.h",
        ],
        Interfaces = new(StringComparer.Ordinal)
        {
            ["ID3D11Device"] = ["CreateTexture2D", "GetImmediateContext", "OpenSharedResource?"],
            // Named although it is only a base: clang leaves out what an interface inherits from one that is not.
            ["ID3D11DeviceChild"] = [],
            ["ID3D11DeviceContext"] =
            [
                "CopyResource",
                "Flush",
                "Map",
                "Unmap",
                "UpdateSubresource",
            ],
            ["ID3D11Multithread"] = ["SetMultithreadProtected"],
            ["ID3D11Resource"] = [],
            ["ID3D11Texture2D"] = ["GetDesc", "GetDevice"],
            ["ID3D12CommandAllocator"] = ["Reset"],
            ["ID3D12CommandList"] = [],
            ["ID3D12CommandQueue"] = ["ExecuteCommandLists", "Signal"],
            ["ID3D12Device"] =
            [
                "CreateCommandAllocator",
                "CreateCommandList",
                "CreateCommandQueue",
                "CreateCommittedResource",
                "CreateFence",
                "GetAdapterLuid",
                "OpenSharedHandle",
            ],
            ["ID3D12DeviceChild"] = [],
            ["ID3D12Fence"] = ["GetCompletedValue", "SetEventOnCompletion"],
            ["ID3D12GraphicsCommandList"] = ["Close", "CopyResource", "Reset", "ResourceBarrier"],
            ["ID3D12Object"] = [],
            ["ID3D12Pageable"] = [],
            ["ID3D12PipelineState"] = [],
            ["ID3D12Resource"] = ["GetDesc"],
            ["IDXGIAdapter"] = ["GetDesc"],
            ["IDXGIAdapter1"] = ["GetDesc1"],
            ["IDXGIDevice"] = ["GetAdapter"],
            ["IDXGIDevice1"] = [],
            ["IDXGIDevice2"] = ["EnqueueSetEvent"],
            ["IDXGIDeviceSubObject"] = [],
            ["IDXGIFactory"] = [],
            ["IDXGIFactory1"] = ["EnumAdapters1?"],
            ["IDXGIKeyedMutex"] = ["AcquireSync?", "ReleaseSync"],
            ["IDXGIObject"] = [],
            ["IDXGIResource"] = ["GetSharedHandle"],
        },
        Functions = new(StringComparer.Ordinal)
        {
            ["d3d11"] = ["D3D11CreateDevice"],
            ["dxgi"] = ["CreateDXGIFactory1"],
            ["kernel32"] =
            [
                "CloseHandle",
                "CreateMutexW",
                "CreateWaitableTimerExW",
                "MapViewOfFile",
                "OpenFileMappingW",
                "ReleaseMutex",
                "SetWaitableTimerEx",
                "UnmapViewOfFile",
                "WaitForMultipleObjects",
                "WaitForSingleObject",
            ],
            ["opengl32"] =
            [
                "glBindTexture",
                "glDeleteTextures",
                "glDisable",
                "glEnable",
                "glFinish",
                "glGenTextures",
                "glGetError",
                "glGetIntegerv",
                "glGetTexLevelParameteriv",
                "glIsEnabled",
                "wglGetCurrentContext",
                "wglGetProcAddress",
            ],
        },
        ReportingErrors = ["CreateWaitableTimerExW", "SetWaitableTimerEx"],
        Values =
        [
            "_LUID",
            "CREATE_WAITABLE_TIMER_HIGH_RESOLUTION",
            "D3D_DRIVER_TYPE",
            "D3D_FEATURE_LEVEL",
            "D3D11_BIND_FLAG",
            "D3D11_BOX",
            "D3D11_CPU_ACCESS_FLAG",
            "D3D11_CREATE_DEVICE_FLAG",
            "D3D11_MAP",
            "D3D11_MAPPED_SUBRESOURCE",
            "D3D11_RESOURCE_MISC_FLAG",
            "D3D11_SDK_VERSION",
            "D3D11_SUBRESOURCE_DATA",
            "D3D11_TEXTURE2D_DESC",
            "D3D11_USAGE",
            "D3D12_COMMAND_LIST_TYPE",
            "D3D12_COMMAND_QUEUE_DESC",
            "D3D12_COMMAND_QUEUE_FLAGS",
            "D3D12_CPU_PAGE_PROPERTY",
            "D3D12_FENCE_FLAGS",
            "D3D12_HEAP_FLAGS",
            "D3D12_HEAP_PROPERTIES",
            "D3D12_HEAP_TYPE",
            "D3D12_MEMORY_POOL",
            "D3D12_RESOURCE_ALIASING_BARRIER",
            "D3D12_RESOURCE_BARRIER",
            "D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES",
            "D3D12_RESOURCE_BARRIER_FLAGS",
            "D3D12_RESOURCE_BARRIER_TYPE",
            "D3D12_RESOURCE_DESC",
            "D3D12_RESOURCE_DIMENSION",
            "D3D12_RESOURCE_FLAGS",
            "D3D12_RESOURCE_STATES",
            "D3D12_RESOURCE_TRANSITION_BARRIER",
            "D3D12_RESOURCE_UAV_BARRIER",
            "D3D12_TEXTURE_LAYOUT",
            "DXGI_ADAPTER_DESC",
            "DXGI_ADAPTER_DESC1",
            "DXGI_ADAPTER_FLAG",
            "DXGI_ERROR_NOT_FOUND",
            "DXGI_FORMAT",
            "DXGI_SAMPLE_DESC",
            "E_INVALIDARG",
            "FILE_MAP_READ",
            "GL_NO_ERROR",
            "GL_SCISSOR_TEST",
            "GL_TEXTURE_2D",
            "GL_TEXTURE_BINDING_2D",
            "GL_TEXTURE_HEIGHT",
            "GL_TEXTURE_WIDTH",
            "GL_COLOR_BUFFER_BIT",
            "GL_NEAREST",
            "TIMER_ALL_ACCESS",
            "WAIT_ABANDONED",
            "WAIT_FAILED",
            "WAIT_OBJECT_0",
        ],
    };

    // What only the tests call.
    public static readonly Bindings Tests = new()
    {
        Name = "tests",
        Namespace = "Spout2.NET.Tests.Native",
        FunctionsUse = ["Spout2.NET.Native"],
        Output = ["tests", "Spout2.NET.Tests", "Native", "Generated"],
        Headers = ["windows.h", "d3d12.h", "GL/gl.h"],
        Traverse = ["um/GL/gl.h", "um/d3d12.h", "um/wingdi.h", "um/winuser.h"],
        Interfaces = [],
        Functions = new(StringComparer.Ordinal)
        {
            ["d3d12"] = ["D3D12CreateDevice"],
            ["gdi32"] = ["ChoosePixelFormat", "SetPixelFormat"],
            ["opengl32"] =
            [
                "glGetString",
                "glGetTexImage",
                "glTexImage2D",
                "glTexParameteri",
                "glTexSubImage2D",
                "wglCreateContext",
                "wglDeleteContext",
                "wglMakeCurrent",
            ],
            ["user32"] = ["CreateWindowExW", "DestroyWindow", "GetDC", "ReleaseDC"],
        },
        Values =
        [
            "GL_NEAREST",
            "GL_RENDERER",
            "GL_TEXTURE_2D",
            "GL_TEXTURE_MIN_FILTER",
            "GL_UNSIGNED_BYTE",
            "PFD_DOUBLEBUFFER",
            "PFD_DRAW_TO_WINDOW",
            "PFD_SUPPORT_OPENGL",
            "PIXELFORMATDESCRIPTOR",
            "tagPIXELFORMATDESCRIPTOR",
            "WS_OVERLAPPEDWINDOW",
        ],
    };

    public required string Name { get; init; }

    public required string Namespace { get; init; }

    /// <summary>The other namespaces whose types the functions take.</summary>
    public string[] FunctionsUse { get; init; } = [];

    public required string[] Output { get; init; }

    public required string[] Headers { get; init; }

    /// <summary>The headers whose declarations are read, in the SDK's folders.</summary>
    public required string[] Traverse { get; init; }

    /// <summary>
    /// The interfaces and the methods called on each. A name that ends in a question mark returns its result
    /// to the caller, because a failure is one of the answers; every other method throws on failure.
    /// </summary>
    public required Dictionary<string, string[]> Interfaces { get; init; }

    /// <summary>The functions called, by library.</summary>
    public Dictionary<string, string[]> Functions { get; init; } = [];

    /// <summary>The functions whose failure is read as the thread's last error.</summary>
    public string[] ReportingErrors { get; init; } = [];

    /// <summary>The structs, enums and constants used.</summary>
    public string[] Values { get; init; } = [];
}
