using System.Diagnostics;
using CloudPeg.Application.Command;
using CloudPeg.Application.Service;
using CloudPeg.Application.Utility;
using CloudPeg.Domain.Model;
using CloudPeg.Helper;
using Microsoft.AspNetCore.Mvc;
using CloudPeg.Models;
using FFMpegCore;
using FFMpegCore.Arguments;
using FFMpegCore.Enums;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.StaticFiles;
using Newtonsoft.Json;

namespace CloudPeg.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly IFsService _fsService;
    private readonly IProcessingOptionsService _processingOptionsService;
    private readonly IProcessingQueue _processingQueueService;
    private readonly ISupportedCodecService _supportedCodecService;
    private readonly IProcessingService _processingService;

    public HomeController(ILogger<HomeController> logger, IFsService fsService, IProcessingOptionsService processingOptionsService,
        IProcessingQueue processingQueueService, ISupportedCodecService  supportedCodecService, IProcessingService processingService)
    {
        _logger = logger;
        _fsService = fsService;
        _processingOptionsService = processingOptionsService;
        _processingQueueService = processingQueueService;
        _supportedCodecService = supportedCodecService;
        _processingService = processingService;
    }
    
    [HttpPost]
    public async Task<IActionResult> Process([FromBody]ProcessFileCommand command)
    {
        var resource = await _fsService.GetFileRealPath(command.FilePath);
        var parentDir = _fsService.GetParentDirectory(resource);
        var mediaInfo = await FFProbe.AnalyseAsync(resource.RealPath); 
        var processRequest = new ProcessingRequest(resource, 
            command.Template, parentDir, mediaInfo, command.VideoStreams, command.AudioStreams, command.SubtitleStreams,  command.IsSample);
         
        await _processingQueueService.EnqueueForProcessing(processRequest);
       
        
        return Json(mediaInfo, new System.Text.Json.JsonSerializerOptions()
        {
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
        });
    }

    [HttpPost]
    public async Task<IActionResult> CancelProcessing([FromBody] ProcessingInfo processRequest)
    {
        
        await _processingQueueService.CancelProcessing(processRequest.ProcessRequest.Id);
        
       
        return Json(new {});
    }
    
    [HttpPost]
    public async Task<IActionResult> RemoveEnqueuedItem([FromBody] ProcessingInfo processRequest)
    {
        _processingQueueService.RemoveFromQueue(processRequest.ProcessRequest.Id);
        return Json(new {});
    }
    
    [HttpPost]
    public async Task<IActionResult> GetMediaInfo([FromBody] ProcessFileCommand processRequest)
    {
        if (processRequest?.FilePath is null)
        {
            return Json(new {});
        }
        var resource = await _fsService.GetFileRealPath(processRequest.FilePath);

        if (resource.Type != "file")
            return Json(new { });

        try
        {
            var mediaInfo = await FFProbe.AnalyseAsync(resource.RealPath);
            var info = new MediaInfo(mediaInfo);
            return Json(info);
        }
        catch (Exception e)
        {
            
        } 
        return Json(new { });
    }

    [HttpPost]
    public async Task<IActionResult> GetProcessorCommand([FromBody] ProcessFileCommand command)
    {
        var resource = await _fsService.GetFileRealPath(command.FilePath);
        var parentDir = _fsService.GetParentDirectory(resource);
        var mediaInfo = await FFProbe.AnalyseAsync(resource.RealPath); 
        var processRequest = new ProcessingRequest(resource, 
            command.Template, parentDir, mediaInfo, command.VideoStreams, command.AudioStreams, command.SubtitleStreams,  command.IsSample);
        
        var commandText = await _processingService.GetProcessingCommand(new List<ProcessingInfo>() { new ProcessingInfo(processRequest) });
        
        return Json(new {command = commandText});
    }
    
    [HttpPost]
    public async Task<IActionResult> AddConversionTemplate([FromBody] TemplateCommand command)
    {
        await _processingOptionsService.AddTemplate(command.Template);
        return Json(new { });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteConversionTemplate([FromBody] TemplateCommand command)
    {
        await _processingOptionsService.DeleteTemplate(command.Template);
        return Json(new { });
    }

    public async Task<IActionResult> GetSupportedCodecs()
    {
        var decoders = _supportedCodecService.GetSupportedDecoders();
        var encoders = _supportedCodecService.GetSupportedEncoders();
        return Json(new
        { decoders,
            encoders
        });
    }

    public IActionResult Index()
    {
        // return Content(System.IO.File.ReadAllText("/wwwroot/dist/index.html"), "text/html");
        return Redirect("~/dist/index.html"); 
    }

    public async Task<IActionResult> GetConversionTemplates()
    {
        var templates = await  _processingOptionsService.GetConversionTemplates();
        return Json(templates);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
    
    public IActionResult GetVersion()
    {
        return Json(new
        {
            Version = VersionHelper.GetVersion()
        });
    }

    
    
}