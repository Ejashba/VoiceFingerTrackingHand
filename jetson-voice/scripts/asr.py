#!/usr/bin/env python3
# coding: utf-8

import sys

from jetson_voice import ASR, AudioInput, ConfigArgParser, list_audio_devices
from NatLang_to_Calculation import NatLangFuncs

import socket

class VoiceCommand:

    def __init__(self, host, port):
        
        self.parser = ConfigArgParser()

        self.parser.add_argument('--model', default='quartznet', type=str, help='path to model, service name, or json config file')
        self.parser.add_argument('--wav', default=None, type=str, help='path to input wav/ogg/flac file')
        self.parser.add_argument('--mic', default='11', type=str, help='device name or number of input microphone')
        self.parser.add_argument('--list-devices', action='store_true', help='list audio input devices')
        self.parser.add_argument('--mode', default='calc', type=str, help='calc OR spell') # two modes currently supported

        self.args = self.parser.parse_args()
        #print(args)

        self.spell_max = 10
        self.ENCODING = 'ISO-8859-1'
        self.host = host
        self.port = port

        #self._initSocket()
        
        # list audio devices
        if self.args.list_devices:
            list_audio_devices()
            sys.exit()
            
        # load the model
        self.asr = ASR(self.args.model)

        self.lang2num = NatLangFuncs()


    def processAudio(self):

        # create the audio input stream
        self.stream = AudioInput(wav=self.args.wav, mic=self.args.mic, 
                            sample_rate=self.asr.sample_rate, 
                            chunk_size=self.asr.chunk_size)

        #self._initSocket()
        #print("Initializing Socket...")

        # run transcription
        for samples in self.stream:
            #self._initSocket()
            #print("Initializing Socket...")
            results = self.asr(samples)
            
            if self.asr.classification:
                print(f"class '{results[0]}' ({results[1]:.3f})")
            else:
                for transcript in results:
                    print(transcript['text'])
                    
                    if transcript['end']: 

                        if self.args.mode == 'calc':
                            ans = self.lang2num.sentenceToAnswer(transcript['text'])
                        elif self.args.mode == 'spell':
                            ans = transcript['text']
                            ans = ans.replace('spell', '').replace(' ', '').replace('.', '')
                            ans = ans[:self.spell_max]
                            ans = ','.join([c for c in ans])
                        else:
                            raise Exception('--mode must be either calc or spell')

                        print(transcript['text']) #returns string with period
                        print(ans)

                        try:
                            self._initSocket()
                            self.send(ans)
                            self.socket.close()
                        except OSError:
                            print('Must wait for previous command to finish')

          
        print('\naudio stream closed.')

        #self.socket

    def _initSocket(self):
        self.socket = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.socket.bind((self.host, self.port+1))
        self.socket.connect((self.host, self.port))
        #except Exception as e:
        #    print
        #self.socket.bind((self.host, self.port))
    
    def send(self, msg: str):
        self.socket.sendto(msg.encode('utf-8'), (self.host, self.port))
        print('sent msg: ' + msg)
        #self.socket.sendto(bytes(msg, self.ENCODING), (self.host, self.port))

if __name__ == "__main__":
    host = "192.168.1.92"
    port = 50007
    voice_command = VoiceCommand(host, port)
    voice_command.processAudio()
