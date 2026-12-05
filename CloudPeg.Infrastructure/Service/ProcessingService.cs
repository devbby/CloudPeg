using CloudPeg.Application.Command;
using CloudPeg.Application.Service;
using CloudPeg.Application.Utility;
using CloudPeg.Domain.Model;
using CloudPeg.Domain.Model.CodecArguments;
using FFMpegCore;
using FFMpegCore.Arguments;
using FFMpegCore.Enums;
using MediatR;

namespace CloudPeg.Infrastructure.Service;


public class ProcessingService : IProcessingService
{
    private readonly IMediator _mediator;
    private readonly IProcessingQueue _processingQueue;
    private Timer? _timer;

    public ProcessingService(IMediator mediator, IProcessingQueue processingQueue)
    {
        _mediator = mediator;
        _processingQueue = processingQueue;
    }

    public async Task BeginProcessing()
    {
        _timer = new Timer(async state =>
            {
                var queue = _processingQueue.GetQueue();
                var toProcess = queue
                    .Where(x => x.Status == ProcessingStatus.Enqueued)
                    .ToList();
                
                if(queue.Count(x => x.Status == ProcessingStatus.Processing) <1)
                    await ProcessItems(toProcess);    
                    
                await _mediator.Send(new NotifyProcessingStatusCommand(_processingQueue.GetQueue()));
            },
        null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    public async Task ProcessItems(List<ProcessingInfo> items)
    {

        foreach (var item in items)
        {
            try
            {
                await ProcessItem(item);

            }
            catch (Exception e)
            {
                item.SetError(e.Message);
            }
        }
        
        
    }

    public Task<string> GetProcessingCommand(List<ProcessingInfo> items)
    {
        var command = "";
        foreach (var processingInfo in items)
        {
            command += "ffmpeg "+  GetArgumentProcessor(processingInfo).Arguments + Environment.NewLine + Environment.NewLine + ""; 
        }
        return Task.FromResult(command);
    }

    private async Task ProcessItem(ProcessingInfo itemToProcess)
    {
        itemToProcess.Status =  ProcessingStatus.Processing;
        var template = itemToProcess.ProcessRequest.Template;
        var sampleDuration = 5;
        var outputName = itemToProcess.ProcessRequest.Resource.BaseName.Split(itemToProcess.ProcessRequest.Resource.Extension)[0] 
                         + " "+itemToProcess.ProcessRequest.Template.EncoderVideoCodec+".mkv";
        var inputPath = itemToProcess.ProcessRequest.Resource.RealPath;
        
        
        
        // if(itemToProcess.ProcessRequest.IsSample)
        // {
        //     var info = new FileInfo(itemToProcess.ProcessRequest.Resource.RealPath);
        //     var subOutputName = Path.Join(info.Directory.FullName, info.Name.Split(info.Extension)[0] + "_sample" + info.Extension);
        //     // await FFMpeg.SubVideoAsync(item.ProcessRequest.Resource.RealPath,
        //     //     subOutputName,
        //     //     TimeSpan.FromMinutes(20),
        //     //     TimeSpan.FromMinutes(25)
        //     // );
        //
        //
        //
        //
        //
        //     var sampleProcessor = FFMpegArguments
        //         .FromFileInput(inputPath, true, options =>
        //         {
        //             options.WithCustomArgument("-ss 00:05:50");
        //             options.WithCustomArgument("-t 00:05:00");
        //
        //         })
        //         .OutputToFile(subOutputName, true, options =>
        //         {
        //             options.WithCustomArgument("-map 0");
        //             options.WithCustomArgument("-c copy");
        //             
        //         })
        //         .NotifyOnProgress((percentage) =>
        //         {
        //             Console.WriteLine($"Creating sample: {percentage}%");
        //
        //         }, TimeSpan.FromMinutes(sampleDuration))
        //         .CancellableThrough(itemToProcess.ProcessRequest.Token);
        //     
        //     var sampleFfmpegLine = $"ffmpeg {sampleProcessor.Arguments} ";
        //     Console.WriteLine(sampleFfmpegLine);
        //     await sampleProcessor.ProcessAsynchronously();
        //     inputPath = subOutputName;
        //     outputName = itemToProcess.ProcessRequest.Resource.BaseName.Split(itemToProcess.ProcessRequest.Resource.Extension)[0] + " "+itemToProcess.ProcessRequest.Template.EncoderVideoCodec+"_sample.mkv";
        // }
        
        var processor = GetArgumentProcessor(itemToProcess);

        var ffmpegLine = $"ffmpeg {processor.Arguments} ";
        Console.WriteLine(ffmpegLine);

        itemToProcess.Info += $"{Environment.NewLine}{Environment.NewLine} {ffmpegLine} {Environment.NewLine}";
        
        await processor.ProcessAsynchronously();
        
        
    }

    private static FFMpegArgumentProcessor GetArgumentProcessor(ProcessingInfo itemToProcess  )
    {
        var outputName =
            itemToProcess.ProcessRequest.Resource.BaseName.Split(itemToProcess.ProcessRequest.Resource.Extension)[0]
            + " " + itemToProcess.ProcessRequest.Template.EncoderVideoCodec;
        
        outputName = outputName + (itemToProcess.ProcessRequest.IsSample ? ".sample." : "") + ".mkv";
        
        string inputPath = itemToProcess.ProcessRequest.Resource.RealPath;
        ConversionTemplate template = itemToProcess.ProcessRequest.Template;
        var processor = FFMpegArguments
            .FromFileInput(inputPath, true, options =>
            {

                if (itemToProcess.ProcessRequest.IsSample)
                {
                    options.WithCustomArgument("-ss 00:05:50");
                    options.WithCustomArgument("-t 00:05:00");
                }
                
                // options.WithVideoCodec(item.ProcessRequest.MediaInfo.PrimaryVideoStream.CodecName);
                
                if (template.UseHardwareDecoding)
                {
                    var hasDevice = Enum.TryParse<HardwareAccelerationDevice>(template.HwDevice, out var device);
                    options.WithHardwareAcceleration(
                        hasDevice ? device : HardwareAccelerationDevice.Auto);

                    
                    // options.WithCustomArgument("-hwaccel_output_format vaapi");
                    // options.WithCustomArgument("-vaapi_device /dev/dri/renderD128");
                    
                    // options.WithVideoCodec(mediaInfo.Format.FormatLongName);
                    // options.Resize(1280, 720);
                }
                
                if(template.InputArguments != null)
                {
                    foreach (var argument in template.InputArguments)
                    {
                        options.WithCustomArgument(argument.Argument);
                    }
                }
                
                // if(template.DecoderArguments != null)
                // {
                //     foreach (var argument in template.DecoderArguments)
                //     {
                //         options.WithCustomArgument(argument.Argument);
                //     }
                // }
                
            })
            .OutputToFile(Path.Join(itemToProcess.ProcessRequest.ParentDir, outputName),true, options =>
            {
                // map streams
                options.SelectStreams(
                    itemToProcess.ProcessRequest.VideoStreams
                        .Union(itemToProcess.ProcessRequest.AudioStreams)
                        .Union(itemToProcess.ProcessRequest.SubtitleStreams)
                    // item.ProcessRequest.MediaInfo.VideoStreams.Select(x=>x.Index)
                    // .Union(item.ProcessRequest.MediaInfo.AudioStreams.Select(x=>x.Index)
                    // .Union(item.ProcessRequest.MediaInfo.SubtitleStreams.Select(x=>x.Index))
                    // )
                );
                
                options
                    // .WithVideoCodec("hevc_vaapi")
                    .WithVideoCodec(template.EncoderVideoCodec)
                    .WithAudioCodec("libopus")
                    .ForceFormat("matroska");     
                
                options.WithCustomArgument("-ac 2");
                
                
                if (template.UseHardwareEncoding)
                {
                    
                }
                
                if(template.OutputArguments != null)
                {
                    foreach (var argument in template.OutputArguments)
                    {
                        if (argument is IScaleCodecArgument scaleArg)
                        {
                            if (itemToProcess.ProcessRequest.MediaInfo?.PrimaryVideoStream.Height ==
                                scaleArg.Height &&
                                itemToProcess.ProcessRequest.MediaInfo?.PrimaryVideoStream.Width == scaleArg.Width)
                            {
                                Console.WriteLine("Skipping scale filter, original and target size match!");
                                options.WithCustomArgument(scaleArg.GetScalelessArgument());
                            }
                            else
                            {
                                options.WithCustomArgument(scaleArg.GetScaledArgument());
                            }
                            continue;
                        }
                        else
                        {
                            options.WithCustomArgument(argument.Argument);
                        }
                    }
                }
                
                   
                // .WithVideoFilters(filter =>
                // {
                //     // software only filters
                //     // filter.Scale(VideoSize.Ed);
                // });
                // options.WithCustomArgument("-vf scale_vaapi=w=-1:h=480");
                // foreach (var streamIndex in item.ProcessRequest.AudioStreams)
                // {
                //     options.SelectStream(streamIndex, 0 , Channel.Audio);
                // }
                // foreach (var streamIndex in item.ProcessRequest.VideoStreams)
                // {
                //     options.SelectStream(streamIndex, 0 , Channel.Video);
                // }
                // foreach (var streamIndex in item.ProcessRequest.SubtitleStreams)
                // {
                //     options.SelectStream(streamIndex, 0 , Channel.Subtitle);
                // }
                
                
                
                
                
                
                // foreach (var argument in template.HwEncoderArguments)
                // {
                //     options.WithCustomArgument(argument.Argument);
                // }
            })
            .WithLogLevel(FFMpegLogLevel.Error) 
            .NotifyOnProgress((percentage) =>
            {
                if (itemToProcess.ProcessRequest.ProcessingStarted == default)
                {
                    itemToProcess.ProcessRequest.ProcessingStarted = DateTime.Now;
                }

                var passed = DateTime.Now - itemToProcess.ProcessRequest.ProcessingStarted;
                itemToProcess.ProcessRequest.Progress = percentage;
                var eta = CloudPeg.Application.Utility.EtaUtility.EstimateRemainingTime(percentage, passed);
                itemToProcess.ProcessRequest.Eta =
                    $"{eta.Hours:00}:{eta.Minutes:00}:{eta.Seconds:00} ";
                
                // Console.WriteLine($"Progress: {percentage}%");
                if (percentage >= 100)
                {
                    itemToProcess.Status = ProcessingStatus.Completed;
                    itemToProcess.ProcessRequest.ProcessingEnded = DateTime.Now;
                }
                
            },  itemToProcess.ProcessRequest.MediaInfo.Duration) 
            .CancellableThrough(itemToProcess.ProcessRequest.Token);
        return processor;
    }
}
