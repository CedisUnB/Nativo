
import { Alert } from 'react-native';
import RNFS from 'react-native-fs';

export default async function DownloadFile(fileName:string, fileUrl: string) {
    const filePath = `${RNFS.DownloadDirectoryPath}/${fileName}.pdf`;

    try {
        const downloadResult = await RNFS.downloadFile({
            fromUrl: fileUrl,
            toFile: filePath,
        }).promise;

        if (downloadResult.statusCode === 200) {
            Alert.alert('Download concluído', `O arquivo foi salvo com sucesso em ${filePath}!`);
        } else {
            console.warn('Falha no download. Código:', downloadResult.statusCode);
            Alert.alert('Erro', 'Não foi possível baixar o arquivo.');
        }
    } catch (error) {
        console.warn('Erro ao baixar o PDF:', error);
        Alert.alert('Erro', 'Ocorreu um problema ao baixar o arquivo.');
    }
};